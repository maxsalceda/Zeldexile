"""Etapa 51e: pinta barra e cós do calção, cós, cordão e laço da calça e a gola da camisa pela posição de cada texel.

  python Tools/Kaya/k51e_pinta_bordas.py        (Python do sistema, ~20 s)
Lê k51d_bordas.npz e as texturas de Builds/kaya/saida; grava as versões finais em Builds/kaya/saida/bordas (é de lá que o
k54 as pega). As originais não mudam.
"""
import os
import sys
import time
from multiprocessing import Pool

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from k51c_pinta_maos import texels, SAI
import kaya_orelha
import kaya_gola

SAIDA = os.path.join(SAI, 'saida'); BORDAS = os.path.join(SAIDA, 'bordas')
CORDAO = np.array([181.0, 172.0, 160.0])
rng = np.random.default_rng(11)


def lum(c):
    return c[..., 0] * 0.299 + c[..., 1] * 0.587 + c[..., 2] * 0.114


def pontos(pool, uv, atr, T):
    """Índice de cada texel sob as faces e os atributos (por canto) ali."""
    k = 12; a = np.asarray(atr, np.float64); z = np.zeros(a.shape[:2] + (1,))
    b = pool.starmap(texels, [(uv[i::k], a[i::k], z[i::k], T) for i in range(k)])
    ids = np.concatenate([x[0] for x in b]); v = np.concatenate([x[1] for x in b])
    ids, prim = np.unique(ids, return_index=True)
    return ids, v[prim]


def risco(d, meia, f):
    return np.clip((meia + f - np.abs(d)) / (2 * f), 0, 1)


def poe(c, alvo, f):
    return c + (np.asarray(alvo, np.float64) - c) * np.asarray(f)[..., None]


def franzido(along, desce, passo, minimo, maximo, seme, larg=0.00075):
    """Traços curtos e afinados que nascem de uma costura: 'along' ao longo dela, 'desce' para longe (metros)."""
    r = np.random.default_rng(seme); n = int(np.ceil((along.max() - along.min()) / passo)) + 3
    pos = along.min() + (np.arange(n) - 1) * passo + r.uniform(-0.32, 0.32, n) * passo; comp = r.uniform(minimo, maximo, n) * np.where(r.random(n) < 0.22, 0.45, 1); incl = r.uniform(-0.10, 0.10, n)
    k = np.clip(np.round((along - along.min()) / passo).astype(int) + 1, 1, n - 2); f = np.zeros(len(along))
    for d in (-1, 0, 1):
        j = k + d; t = np.clip(desce / comp[j], 0, 1); meia = larg * (1 - t) ** 0.8
        f = np.maximum(f, np.where((desce > -0.0005) & (desce < comp[j]), np.clip((meia + 0.00025 - np.abs(along - pos[j] - incl[j] * desce)) / 0.0005, 0, 1), 0))
    return f


def distancia(a):
    q, g = a; m = np.full(len(q), np.inf, np.float32)
    for i in range(0, len(q), 2000):
        b = q[i:i + 2000]; m[i:i + 2000] = np.sqrt(np.maximum((b ** 2).sum(1)[:, None] + (g ** 2).sum(1)[None] - 2 * b @ g.T, 0).min(1))
    return m


def ret(r, T):
    """Grade de texels de um retângulo reservado (com 1 bloco de folga pintado em volta) e as coordenadas 0..1 nele."""
    u0, v0, u1, v1 = r; g = 6 / T
    x = np.arange(int((u0 - g) * T), int((u1 + g) * T) + 1); y = np.arange(int((v0 - g) * T), int((v1 + g) * T) + 1); X, Y = np.meshgrid(x, y)
    return Y * T + X, ((X + 0.5) / T - u0) / (u1 - u0), ((Y + 0.5) / T - v0) / (v1 - v0)


if __name__ == '__main__':
    from PIL import Image
    t0 = time.time(); z = np.load(os.path.join(SAI, 'k51d_bordas.npz')); os.makedirs(BORDAS, exist_ok=True)
    with Pool(8) as pool:
        # ---------- corpo ----------
        img = np.asarray(Image.open(os.path.join(SAIDA, 'kaya_corpo_cor.png')).convert('RGB'))[::-1].astype(np.float64); T = img.shape[0]; c = img.reshape(-1, 3).copy()
        ids, a = pontos(pool, z['corpo_uv'], np.concatenate([z['corpo_p'], z['corpo_barra'][..., None], z['corpo_cintura'][..., None], z['corpo_lado'][..., None]], 2), T)
        p, s, w, la = a[:, :3], a[:, 3], a[:, 4], a[:, 5]; v = c[ids]
        eh = v[:, 2] > v[:, 0] + 12; azul = np.median(v[eh & (s > 0.05) & (w > 0.05)], 0); pele = np.median(v[~eh & (s < -0.03) & (s > -0.06)], 0); barriga = np.median(v[~eh & (w < -0.015) & (w > -0.04)], 0)
        px = 0.0006
        dentro = np.clip(s / px + 0.5, 0, 1) * np.clip(w / px + 0.5, 0, 1)
        fundo = np.where(((s < 0.004) & (s > -0.032))[:, None], pele, np.where(((w < 0.004) & (w > -0.017))[:, None], barriga, v))
        fundo = poe(fundo, pele * [0.80, 0.70, 0.66], np.clip((s + 0.0030) / 0.0012, 0, 1) * (s < 0.002) * (w > 0.05))
        t = np.repeat(azul[None], len(ids), 0); esc = azul * 0.66
        t = poe(t, esc, risco(s - 0.0004, 0.0007, 0.0005)); t = poe(t, esc, 0.85 * risco(s - 0.0125, 0.0005, 0.0005))
        t = poe(t, esc, risco(w - 0.0004, 0.0007, 0.0005)); t = poe(t, azul * 0.86, np.clip((0.0275 - w) / 0.0008, 0, 1)); t = poe(t, esc, risco(w - 0.0280, 0.0007, 0.0005))
        ang = np.arctan2(p[:, 1], p[:, 0]) * 0.135
        t = poe(t, esc, 0.9 * franzido(ang, w - 0.0280, 0.0155, 0.008, 0.026, 3)); t = poe(t, esc, 0.7 * franzido(ang, 0.0280 - w, 0.0095, 0.004, 0.011, 4, 0.0005))
        t = poe(t, esc, 0.75 * risco(la * 0.085, 0.0005, 0.0005) * (w > 0.028) * (s > 0.0005))
        c[ids] = fundo * (1 - dentro[:, None]) + t * dentro[:, None]
        # as linhas da orelha
        ore = np.load(os.path.join(SAI, 'k51d_orelha.npz')); ids, a = pontos(pool, ore['uv'], ore['p'], T); traco, concha = kaya_orelha.desenha(a)
        # a pintura de origem tinha rabiscos ali: fica a pele lisa (o que é bem escuro é raiz de cabelo) e, por cima, só o nosso desenho
        limpa = np.clip((lum(c[ids]) - 55) / 30, 0, 1); c[ids] = poe(c[ids], pele, limpa)
        c[ids] = c[ids] * (1 - 0.17 * concha[:, None] * np.array([0.5, 1.0, 1.1])); c[ids] = poe(c[ids], pele * [0.50, 0.36, 0.33], traco)
        Image.fromarray(np.clip(np.rint(c.reshape(T, T, 3)[::-1]), 0, 255).astype(np.uint8)).save(os.path.join(BORDAS, 'kaya_corpo_cor.png'))
        print('[k51e] corpo: calção %s, pele %s (%.0f s)' % (azul.astype(int), pele.astype(int), time.time() - t0))
        # ---------- traje ----------
        img = np.asarray(Image.open(os.path.join(SAIDA, 'kaya_traje_cor.png')).convert('RGB'))[::-1]; T = img.shape[0]; c = img.reshape(-1, 3).astype(np.float32).copy(); antes = c.copy()
        ids, a = pontos(pool, z['calca_uv'], np.concatenate([z['calca_p'], z['calca_sai'][..., None], z['calca_n']], 2), T)
        p, sa, nn = a[:, :3], a[:, 3] * 1000, a[:, 4:7]; v = c[ids].astype(np.float64); ex, ey, zc, xn = z['calca_eixo']
        base = np.median(v[(p[:, 2] < 0.94) & (v[:, 2] > v[:, 0] + 8)], 0); esc = base * [0.52, 0.56, 0.60]
        th = np.arctan2(p[:, 1] - ey, p[:, 0] - ex) + np.pi / 2; frente = (np.abs(p[:, 0] - xn) < 0.044) & (p[:, 1] < -0.06)
        costura = frente & (p[:, 2] < 0.880) & (np.abs(p[:, 0] - xn) < 0.012) & (lum(v) < lum(base) * 0.75) & (np.abs(sa) < 1.0); xc = np.median(p[costura, 0]) if costura.sum() > 20 else xn
        # perto do laço e do cós, pano limpo
        from_laco = frente & (p[:, 2] > 0.876); limpa = np.maximum(np.clip((p[:, 2] - 0.9655) / 0.003, 0, 1), from_laco * np.clip((p[:, 2] - 0.878) / 0.003, 0, 1) * np.clip((0.044 - np.abs(p[:, 0] - xn)) / 0.004, 0, 1))
        t = poe(v, base, limpa)
        t = poe(t, esc, risco(p[:, 0] - xc, 0.0006, 0.0004) * from_laco * (np.abs(nn[:, 0]) < 0.8))
        along = np.where(th > np.pi, th - 2 * np.pi, th) * 0.128
        t = poe(t, esc, 0.95 * franzido(along, zc - 0.0030 - p[:, 2], 0.0125, 0.008, 0.026, 5, 0.0009) * ~from_laco)
        t = poe(t, base * 0.80, np.clip((p[:, 2] - (zc - 0.0062)) / 0.0008, 0, 1))                                  # sombra do cordão
        lac = frente * (p[:, 2] > 0.866)
        t = poe(t, esc * 0.8, np.clip((sa - 1.0) / 0.2, 0, 1) * lac)                                               # traço em volta do laço
        t = poe(t, CORDAO, np.clip((sa - 1.45) / 0.25, 0, 1) * lac)
        c[ids] = t
        print('[k51e] calça: pano %s, costura da frente em x %.4f, laço em %.1f%% dos texels da frente (%.0f s)' % (base.astype(int), xc, 100 * (sa[lac > 0] > 1.35).mean(), time.time() - t0))
        n = len(z['tiras_cos']); volta = 0.80
        for i, r in enumerate(z['tiras_cos']):
            ids, u, k = ret(r, T); al = (i + u.ravel()) / n * volta; h = k.ravel() * 0.0665; t = np.repeat((base * 0.97)[None], len(al), 0)
            t = poe(t, esc, 0.95 * franzido(al, h - 0.0045, 0.0098, 0.009, 0.026, 21, 0.0008)); t = poe(t, esc, 0.8 * risco(h - 0.0315, 0.0005, 0.0003)); t = poe(t, base * 0.80, np.clip((0.0062 - h) / 0.0008, 0, 1))
            t = poe(t, base * 0.62, np.clip((h - 0.0385) / 0.0008, 0, 1)); c[ids.ravel()] = t
        for i, r in enumerate(z['tiras_cordao']):
            ids, u, k = ret(r, T); al = (i + u.ravel()) / n * volta; h = k.ravel(); t = np.repeat(CORDAO[None], len(al), 0)
            t = poe(t, CORDAO * 0.72, 0.8 * risco(((al + h * 0.0085) % 0.0058) - 0.0029, 0.00035, 0.00025)); t = poe(t, CORDAO * 0.72, np.clip((np.abs(h - 0.5) - 0.34) / 0.06, 0, 1)); c[ids.ravel()] = t
        ids, u, k = ret(z['no'], T); u = u.ravel(); k = k.ravel(); t = np.repeat(CORDAO[None], len(u), 0)
        for f in (0.60, 0.75, 0.90): t = poe(t, CORDAO * 0.60, risco(((u - f + 0.5) % 1 - 0.5) - 0.10 * np.sin((k - 0.5) * 3), 0.007, 0.004) * np.clip((0.33 - np.abs(k - 0.5)) / 0.08, 0, 1))
        c[ids.ravel()] = t
        for nome, cor in (('liso_calca', base * 0.66),):
            ids, _, _ = ret(z[nome], T); c[ids.ravel()] = cor
        ids, a = pontos(pool, z['camisa_uv'], np.concatenate([z['camisa_gola'][..., None], z['camisa_p']], 2), T); g = z['gola_linha'].astype(np.float32); q = a[:, 1:4].astype(np.float32)
        d = np.concatenate(pool.map(distancia, [(b, g) for b in np.array_split(q, 32)])).astype(np.float64); v = c[ids].astype(np.float64)
        pano = np.median(v, 0) if lum(np.median(v, 0)) > 200 else np.array([249.0, 246.0, 240.0])
        alto = np.clip((a[:, 1 + 2] - 1.405) / 0.02, 0, 1); lim = 0.0170 + 0.016 * alto; t = poe(v, pano, np.clip((lim - d) / 0.004, 0, 1)); c[ids] = t
        ids, _, k = ret(z['vies'], T); c[ids.ravel()] = kaya_gola.pinta(k.ravel(), pano)
        ids, _, _ = ret(z['liso_camisa'], T); c[ids.ravel()] = pano * [0.86, 0.84, 0.81]
        Image.fromarray(np.clip(np.rint(c.reshape(T, T, 3)[::-1]), 0, 255).astype(np.uint8)).save(os.path.join(BORDAS, 'kaya_traje_cor.png'), compress_level=1)
        np.savez_compressed(os.path.join(BORDAS, 'traje_pintado.npz'), m=np.packbits((np.abs(c - antes).max(1) > 0.5).reshape(T, T)[::-1]), lado=T)
        print('[k51e] camisa: pano %s; pronto (%.0f s)' % (pano.astype(int), time.time() - t0))
