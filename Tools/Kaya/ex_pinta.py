"""Luvas e botas do Kaya: pinta as texturas pela medida, como o vq_pinta.py, com uma paleta para cada conjunto.

    python Tools/Kaya/ex_pinta.py [vaqueiro_luvas ...]        (Python do sistema: numpy e PIL)

Grava kaya_ex_<conjunto>_<luvas|botas>_cor.png em Resources/Models/Skinned (ou em EX_CORES). Pinta só o lado esquerdo: o direito divide
a textura com ele.
"""
import json
import os
import sys

import numpy as np
from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import vq_pinta as V  # noqa: E402
from vq_pinta import sobe, faixa, tinge, ruido, pesponto, bordado_estrela, rasteriza, espalha, mm, PALHA, VERDE, LATAO, LATAO_E, LATAO_C  # noqa: E402

RAIZ = V.RAIZ; ENTRA = os.path.join(RAIZ, 'Builds', 'kaya', 'extremos'); SAI = os.environ.get('EX_CORES') or os.path.join(RAIZ, 'Zeldexile', 'Assets', 'Zeldexile', 'Resources', 'Models', 'Skinned'); TAM = {'luvas': 1024, 'botas': 2048}
c3 = lambda *v: np.array(v, float)
# couro: a cor da peça; claro e fundo: as manchas dela; escuro: tiras e vivos; risco e traco: costura e contorno; galao, linha, reforco (palma, biqueira e contraforte)
PALETAS = {
    'vaqueiro': dict(couro=c3(134, 70, 37), claro=c3(160, 90, 49), fundo=c3(98, 49, 27), escuro=c3(74, 37, 24), risco=c3(50, 24, 17), traco=c3(28, 14, 11), galao=VERDE, linha=PALHA, reforco=c3(102, 52, 30), forro=c3(84, 47, 32), sola=c3(66, 40, 29), salto=c3(48, 28, 22), cadarco=PALHA),
    'basico': dict(couro=c3(88, 110, 80), claro=c3(112, 134, 98), fundo=c3(64, 84, 65), escuro=c3(104, 68, 46), risco=c3(38, 50, 40), traco=c3(24, 31, 27), galao=c3(206, 174, 116), linha=c3(216, 194, 144), reforco=c3(66, 85, 67), forro=c3(120, 104, 76), sola=c3(92, 60, 40), salto=c3(66, 42, 32), cadarco=c3(214, 192, 142)),
    'frio': dict(couro=c3(206, 190, 168), claro=c3(228, 216, 198), fundo=c3(168, 150, 134), escuro=c3(150, 66, 48), risco=c3(104, 82, 76), traco=c3(66, 48, 48), galao=c3(196, 84, 60), linha=c3(196, 84, 60), reforco=c3(130, 142, 166), forro=c3(236, 226, 210), sola=c3(110, 84, 70), salto=c3(82, 60, 54), cadarco=c3(186, 78, 56)),
}


def couro(P, k, tom=0.0, base='couro'):
    """Manchas largas e suaves e um grão que quase não se vê."""
    n = 0.62 * ruido(P, 0.060, 1) + 0.38 * ruido(P, 0.021, 2); b = k[base]; cl, fu = (k['claro'], k['fundo']) if base == 'couro' else (b * 1.18, b * 0.80)
    c = b + (cl - b) * np.clip(n * 0.42 + tom, 0, 1)[:, None] + (fu - b) * np.clip(-n * 0.42 - tom, 0, 1)[:, None]; return c * (1 + 0.022 * ruido(P, 0.0035, 3))[:, None]


def faixa_dobra(c, d, forca, k, larg=1.5 * mm):
    """Um risco de dobra e a luz da quina logo ao lado."""
    c = tinge(c, k['claro'], 0.30 * forca * faixa(d, larg * 1.7, larg * 1.6, larg)); return tinge(c, k['fundo'] * 0.86, forca * (1 - sobe(larg * 0.35, larg * 0.95, np.abs(d))))


# ---------------------------------------------------------------- luvas


def t_mao(c, p, k, z, qual):
    dor = p['dor']; costas = sobe(-0.05, 0.35, dor); c = couro(p['P'], k, 0.10); tem_dedo = p['sd'] > 2 * mm
    # palma e polpa dos dedos num couro mais grosso, costurado
    palma = sobe(-0.30, -0.42, dor); r = couro(p['P'], k, base='reforco'); c = c + (r - c) * (palma * 0.92)[:, None]; c = tinge(c, k['risco'], 0.55 * faixa(dor, -0.34, 0.10, 0.06))
    # dobras em cima dos nós: arcos curtos, só no dorso
    for j, forca in (('j2', 0.75), ('j3', 0.62)):
        for o, f in ((-2.3 * mm, 0.7), (0.2 * mm, 1.0), (2.8 * mm, 0.6)): c = faixa_dobra(c, np.where(tem_dedo, p[j] - o, 9), forca * f * sobe(0.40, 0.75, dor) * (np.abs(p[j]) < 0.008), k, 1.0 * mm)
    # e na palma, a linha de cada junta
    for j in ('j2', 'j3'): c = faixa_dobra(c, np.where(tem_dedo, p[j], 9), 0.6 * sobe(-0.45, -0.75, dor) * (np.abs(p[j]) < 0.008), k, 1.1 * mm)
    c = tinge(c, k['fundo'], 0.45 * sobe(0.032, 0.006, p['eixo']) * (p['polegar'] < 0.5)); e, l = p['eixo'], p['lat']; c = tinge(c, k['risco'], 0.50 * faixa(dor, 0.02, 0.11, 0.05) * (tem_dedo & (p['sd'] > 0.020)))      # a costura dos lados de cada dedo
    # a base dos dedos, onde o couro afunda entre um nó e outro
    if qual == 'vaqueiro':
        x, y = l + 0.0005, e - 0.047; m = dor > 0.15; cc = bordado_estrela(c, x, y, 0.0125, cor=k['linha'], segunda=k['galao']); c = np.where(m[:, None], cc, c)
        for s in (-1, 1):                                     # duas linhas de pesponto dos lados da estrela, abrindo para os nós
            q = l - s * (0.0215 + 0.10 * (e - 0.047)); cc = pesponto(c, q, e, 0.0, passo=5.4 * mm, grosso=1.3 * mm, cor=k['linha']); c = np.where((m & (e > 0.012) & (e < 0.082))[:, None], cc, c)
        c = tinge(c, k['fundo'], 0.55 * sobe(9 * mm, 2 * mm, p['d'])); c = pesponto(c, p['d'], p['lat'] + p['dor'] * 0.008, 4.6 * mm, passo=4.6 * mm, grosso=1.15 * mm, cor=k['linha']); c = tinge(c, k['risco'], 0.8 * sobe(2.6 * mm, 1.6 * mm, p['d']))
    else:
        for i in (-1, 0, 1):                                  # a sombra de cada nervura
            pass
    return c * (1 + 0.05 * (costas - 0.5))[:, None]


def t_punho(c, p, k, z, qual):
    c = couro(p['P'], k, 0.02); t, s = p['t'], p['s'] if 's' in p else p['g'] / 360 * 0.25; tot = t.max()
    c = tinge(c, k['fundo'], 0.50 * sobe(10 * mm, 1 * mm, t)); c = tinge(c, k['fundo'], 0.62 * sobe(tot - 0.020, tot - 0.004, t)); c = tinge(c, k['claro'], 0.40 * faixa(t, tot * 0.52, tot * 0.5, tot * 0.2))
    if qual == 'vaqueiro':
        n = 10; o = 0.0150 + 0.0040 * np.cos(np.radians(p['g'] * n)); c = tinge(c, k['reforco'], 0.85 * sobe(0.4 * mm, -0.4 * mm, t - o)); c = tinge(c, k['risco'], 0.8 * faixa(t - o, 0, 1.3 * mm)); c = pesponto(c, o - t, p['g'] / 360 * 0.26, 3.4 * mm, passo=5.2 * mm, grosso=1.3 * mm, cor=k['linha']); c = pesponto(c, t - o, p['g'] / 360 * 0.26, 3.0 * mm, passo=5.2 * mm, grosso=1.3 * mm, cor=k['linha'])
        a = ((p['g'] / 360 * n + 0.5) % 1 - 0.5) * 0.026; b = t - 0.0098; c = tinge(c, k['galao'], sobe(2.4 * mm, 1.8 * mm, np.abs(a) + np.abs(b)) * 0.95)
    else:
        c = pesponto(c, t, p['g'] / 360 * 0.26, 0.030 if qual == 'basico' else 0.006, passo=6.0 * mm, grosso=1.4 * mm, cor=k['linha'])
    return c


# ---------------------------------------------------------------- botas (os campos vêm em milímetros)


def t_cabedal(c, p, k, z, qual):
    P = p['P']; Z, u, w, az = p['z'], p['u'], p['w'], p['az'] % 360; c = couro(P, k, 0.04 - 0.10 * sobe(60, 10, Z)); dentro = sobe(-0.5, 0.5, np.maximum(p['cap'], p['contra'])); r = couro(P, k, base='reforco'); c = c + (r - c) * (dentro * 0.94)[:, None]
    for f in ('cap', 'contra'): c = pesponto(c, np.abs(p[f]) * mm, (P[:, 2] + (P[:, 0] if f == 'cap' else P[:, 1])), 4.2 * mm, passo=5.0 * mm, grosso=1.25 * mm, cor=k['linha']) if qual != 'frio' else c; c = tinge(c, k['risco'], 0.55 * sobe(2.6, 0.8, np.abs(p[f])))
    # o bico gasto, e a poeira junto da vira
    c = tinge(c, k['claro'] if qual != 'frio' else k['reforco'] * 1.22, 0.42 * sobe(p['u'].max() - 34, p['u'].max() - 4, u) * sobe(8, 26, Z)); c = tinge(c, k['traco'], 0.55 * sobe(3.5, -4.5, Z)); c = tinge(c, k['fundo'], 0.35 * sobe(20, 2, Z))
    # dobras: no peito do pé, onde o bico verga, e em volta do tornozelo
    U = p['u'].max(); frente = sobe(0.0, 0.5, np.cos(np.radians(az)))
    for i, (o, f) in enumerate(((0, 0.75), (9, 0.6), (17, 0.40))): d = (u - (U - 88 + o - 0.0052 * (w + 6) ** 2 + 1.2 * np.sin(w * 0.16 + i))) * mm; c = faixa_dobra(c, d, f * sobe(24, 34, Z) * (Z < 74) * sobe(38 - 5 * i, 22 - 5 * i, np.abs(w + 6)), k, 1.5 * mm)
    alto = p['boca'] > 24
    for i, (h, f, meio) in enumerate(((92, 0.70, 78), (104, 0.62, 292), (118, 0.55, 60), (131, 0.42, 250), (112, 0.45, 180))): a = (az - meio + 180) % 360 - 180; d = (Z - (h + 0.0022 * a * a * (1 if i % 2 else -1) * 0.8 + 1.5 * np.sin(np.radians(a * 5 + i * 70)))) * mm; c = faixa_dobra(c, d, f * sobe(62 - 6 * i, 30, np.abs(a)) * alto, k, 1.6 * mm)
    c = tinge(c, k['claro'], 0.26 * faixa(Z, 200, 90, 70) * frente * (qual != 'vaqueiro')); c = tinge(c, k['fundo'], 0.5 * sobe(13, 2, p['boca']))
    if qual == 'vaqueiro':
        g = p['goma']; el = k['galao'] * 0.62 + 6; x = ((az % 180) - 90) * 0.75; nerv = 0.5 + 0.5 * np.cos(x * 2 * np.pi / 3.4); e = el[None] * (0.70 + 0.55 * nerv)[:, None]; m = sobe(-0.4, 0.4, g); c = c + (e - c) * m[:, None]; c = tinge(c, k['traco'], 0.75 * sobe(3.4, 0.6, np.abs(g)) * m); c = tinge(c, k['risco'], 0.5 * sobe(3.0, 0.8, np.abs(g)) * (1 - m)); c = pesponto(c, -g * mm, P[:, 2] + 0.3 * P[:, 1], 4.4 * mm, passo=5.0 * mm, grosso=1.25 * mm, cor=k['linha'])
        d = p['boca'] * mm; c = pesponto(c, d, p['sb'], 5.2 * mm, passo=5.6 * mm, grosso=1.3 * mm, cor=k['linha'])
        u0 = np.median(u[(np.abs(Z - 73) < 1.5) & (np.abs(w + 1) < 3)]); cc = bordado_estrela(c, (w + 1) * mm * 1.04, (u0 - u) * mm * 1.16, 0.0105, cor=k['linha'], segunda=k['galao']); c = np.where(((np.abs(u - u0) < 26) & (np.abs(w + 1) < 24) & (Z > 40))[:, None], cc, c)
    else:
        a = (az + 180) % 360 - 180; x = (P[:, 0] - z['cx']) * 1000; m = np.interp(Z, [90, Z.max()], [8.5, 12.5]); vao = (np.abs(x) < m) & (np.cos(np.radians(az)) > 0.2) & (Z > 121) & (Z < Z.max() - 5); ling = couro(P, k, base='reforco') * 0.80; c = np.where(vao[:, None], ling, c); c = tinge(c, k['traco'], 0.6 * vao * sobe(m - 4, m, np.abs(x)))
        c = pesponto(c, np.where((np.cos(np.radians(az)) > 0.2) & (Z > 121), (np.abs(x) - m - 9.0) * mm, 9), P[:, 2], 0.0, passo=6.0 * mm, grosso=1.3 * mm, cor=k['linha']) if qual == 'basico' else c
        tr = np.abs(a) > 90; c = pesponto(c, np.where(tr, np.abs(np.abs(x) - 0) * mm, 9), P[:, 2], 4.0 * mm, passo=6.0 * mm, grosso=1.3 * mm, cor=k['linha']); c = np.where(tr[:, None], tinge(c, k['risco'], 0.6 * faixa(x, 0, 1.6, 0.5)), c)
        if qual == 'frio':                                    # penugem pintada em volta do pé: pontas curtas, em fileiras desencontradas
            for fila in range(7): h = 118 + fila * 24; q = (az / 360 * 26 + 0.5 * (fila % 2)) % 1 - 0.5; borda = h - 9 * np.sqrt(np.clip(1 - (q / 0.5) ** 2, 0, 1)); c = tinge(c, k['fundo'], 0.55 * faixa(Z, borda, 1.6, 0.7) * (~vao) * (Z < Z.max() - 74 + 40))
    return c


def t_sola(c, p, k, z, qual):
    h = p['h']; c = couro(p['P'], k, base='sola'); c = tinge(c, k['salto'], sobe(-10.0, -11.0, h)); c = tinge(c, k['traco'], 0.75 * faixa(h, -9.9, 1.3, 0.5)); c = tinge(c, k['salto'] * 1.30, 0.5 * sobe(-17, -19.5, h))
    for q in (-14.0, -17.0): c = tinge(c, k['traco'], 0.40 * faixa(h, q, 0.7, 0.4) * (p['u'] < 76))       # o salto é de camadas
    r = (p['s'] / (6.0 * mm)) % 1; return tinge(c, k['linha'], 0.95 * (faixa(h, -5.0, 1.1, 0.4) * (np.abs(r - 0.5) < 0.30)))


def t_chao(c, p, k, z, qual):
    c = couro(p['P'], k, base='salto'); return tinge(c, k['traco'], 0.5 * ((p['u'] / 9) % 1 < 0.22) * ((p['u'] > 146) | (p['u'] < 72)))


# ---------------------------------------------------------------- miudezas (p['uv'] de 0 a 1 na ilha comum)


def t_vies(c, p, k, z, qual):
    m = np.abs(p['uv'][:, 1] - 0.5) * 2; c = np.tile(k['escuro'], (len(m), 1)); c = tinge(c, k['escuro'] * 1.40, 0.55 * faixa(m, 0.0, 0.7, 0.25)); r = (p['uv'][:, 0] * 16) % 1; c = tinge(c, k['traco'], 0.45 * faixa(r, 0.5, 0.13, 0.05)); return tinge(c, k['traco'], sobe(0.46, 0.62, m))


def t_vivo(c, p, k, z, qual):
    m = np.abs(p['uv'][:, 1] - 0.5) * 2; c = np.tile(k['escuro'] * 1.10, (len(m), 1)); c = tinge(c, k['escuro'] * 1.5, 0.5 * faixa(m, 0, 0.5, 0.25)); return tinge(c, k['traco'], sobe(0.50, 0.66, m))


def t_nervura(c, p, k, z, qual):
    m = np.abs(p['uv'][:, 1] - 0.5) * 2; c = np.tile(k['claro'], (len(m), 1)); return tinge(c, k['risco'], sobe(0.40, 0.62, m))


def t_tira(c, p, k, z, qual):
    v = (p['uv'][:, 1] - 0.5) * 2; n = ruido(np.stack([p['uv'][:, 0] * 0.1, v * 0.01, v * 0], 1), 0.012, 5); c = np.tile(k['escuro'], (len(v), 1)) * (1 + 0.06 * n)[:, None]; c = tinge(c, k['escuro'] * 1.35, 0.45 * faixa(np.abs(v), 0.0, 0.7, 0.3)); r = (p['uv'][:, 0] * 18) % 1; c = tinge(c, k['linha'] if qual != 'frio' else PALHA, 0.92 * faixa(np.abs(v), 0.60, 0.10, 0.05) * (np.abs(r - 0.5) < 0.31)); return tinge(c, k['traco'], sobe(0.80, 0.92, np.abs(v)))


def t_galao(c, p, k, z, qual):
    v = (p['uv'][:, 1] - 0.5) * 2; c = np.tile(k['galao'], (len(v), 1)); x = (p['uv'][:, 0] * 11) % 1 - 0.5; d = np.abs(x) + np.abs(v) * 0.5
    c = tinge(c, k['galao'] * 0.66, 0.9 * faixa(d, 0.30, 0.10, 0.05) * (np.abs(v) < 0.72)); c = tinge(c, k['galao'] * 1.12, 0.6 * (d < 0.20)); return tinge(tinge(c, k['galao'] * 0.60, 0.8 * faixa(np.abs(v), 0.78, 0.08, 0.05)), k['traco'], sobe(0.90, 0.98, np.abs(v)))


def t_cadarco(c, p, k, z, qual):
    m = np.abs(p['uv'][:, 1] - 0.5) * 2; r = (p['uv'][:, 0] * 26 + m * 0.6) % 1; c = np.tile(k['cadarco'], (len(m), 1)); c = tinge(c, k['cadarco'] * 0.70, 0.7 * faixa(r, 0.5, 0.28, 0.12)); return tinge(c, k['traco'], 0.9 * sobe(0.50, 0.70, m))


def t_metal(c, p, k, z, qual):
    m = np.abs(p['uv'][:, 1] - 0.5) * 2; c = np.tile(LATAO, (len(m), 1)); c = tinge(c, LATAO_C, 0.8 * faixa(m, 0.10, 0.28, 0.12)); return tinge(c, LATAO_E, sobe(0.42, 0.62, m))


def t_ilhos(c, p, k, z, qual): return V.t_ilhos(c, p)
def t_fivela(c, p, k, z, qual):
    if qual == 'vaqueiro': return V.t_fivela(c, p)
    x, y = np.abs(p['uv'] - 0.5).T * 2; r = x + y; c = np.tile(LATAO, (len(r), 1)); c = tinge(c, LATAO_C, 0.7 * faixa(r, 0.80, 0.12, 0.05)); c = tinge(c, k['galao'] if qual == 'frio' else VERDE, sobe(0.52, 0.47, r)); c = tinge(c, LATAO_C, 0.6 * sobe(0.20, 0.12, r)); return tinge(c, LATAO_E, sobe(0.92, 1.0, r) * 0.9)


def t_pena(c, p, k, z, qual):
    u, v = p['pu'], p['pv']; n = ruido(np.stack([u * 0.01, v * 0.03, u * 0], 1), 0.012, 5); c = np.tile(c3(238, 231, 218), (len(u), 1)); c = tinge(c, c3(206, 196, 186), 0.6 * sobe(0.40, 0.0, v)); c = tinge(c, c3(122, 138, 168), 0.92 * sobe(0.60, 0.80, v + 0.10 * np.abs(u) + 0.02 * n)); c = tinge(c, c3(196, 84, 60), 0.95 * faixa(v + 0.10 * np.abs(u), 0.60, 0.055, 0.02))
    farpa = (v * 15 + np.abs(u) * 4.5) % 1; c = tinge(c, c3(120, 110, 120), 0.26 * faixa(farpa, 0.5, 0.20, 0.10) * (np.abs(u) > 0.10)); c = tinge(c, c3(152, 128, 112), 0.85 * sobe(0.13, 0.07, np.abs(u)) * (v < 0.94)); return tinge(c, c3(80, 72, 86), 0.7 * sobe(0.80, 0.98, np.abs(u)))


def t_forro(c, p, k, z, qual): return np.tile(k['forro'] * 0.80, (len(c), 1)) * (1 + 0.05 * ruido(p['P'], 0.012, 7))[:, None]


TINTAS = {n[2:]: f for n, f in globals().items() if n.startswith('t_') and callable(f)}; MIUDAS = ('vies', 'vivo', 'nervura', 'tira', 'galao', 'cadarco', 'metal', 'ilhos', 'fivela')


def pinta(peca):
    qual = peca.split('_')[0]; k = PALETAS[qual]; z = np.load(os.path.join(ENTRA, peca + '.npz')); L = json.loads(str(z['partes'])); T = TAM[peca.split('_')[1]]; S = T * 2; img = np.zeros((S, S, 3), np.float32); tem = np.zeros((S, S), bool); feito = set(); mais = {'cx': 0.093}
    for i, d in enumerate(L):
        if d['nome'].endswith('_D') or (d['tinta'] == 'forro' and d['nome'].startswith('cabedal')): continue
        if d['tinta'] in MIUDAS + ('pena',):
            if d['tinta'] in feito: continue
            feito.add(d['tinta']); js = [j for j, e in enumerate(L) if e['tinta'] == d['tinta'] and not e['nome'].endswith('_D')]
        else: js = [i]
        for j in js:
            X, F, UV = z['%d|X' % j], z['%d|F' % j], z['%d|UV' % j]; campos = L[j]['campos']; nomes = ['x_', 'y_', 'z_'] + campos; Q = np.concatenate([X] + [z['%d|c|%s' % (j, n)][:, None] for n in campos], 1).astype(np.float64)[F]
            for n in ('g', 'az'):
                if n in campos: q = nomes.index(n); a = Q[:, :, q]; m = a.max(1) - a.min(1) > 180; a[m] = np.where(a[m] < 180, a[m] + 360, a[m]); Q[:, :, q] = a
            for n in ('s', 'sb'):
                if n in campos: q = nomes.index(n); a = Q[:, :, q]; tot = np.nanmax(a); m = a.max(1) - a.min(1) > tot * 0.5; a[m] = np.where(a[m] < tot * 0.5, a[m] + tot, a[m]); Q[:, :, q] = a
            if j == js[0] and len(js) > 1: todos = np.concatenate([z['%d|UV' % q].reshape(-1, 2) for q in js]); lo, hi = todos.min(0), todos.max(0)
            elif len(js) == 1: lo, hi = UV.reshape(-1, 2).min(0), UV.reshape(-1, 2).max(0)
            A, onde = rasteriza(UV * S, np.concatenate([Q, UV], 2), S); A = A[onde].astype(np.float64); p = {n: A[:, q] for q, n in enumerate(nomes)}; p['P'] = A[:, :3]; p['uv'] = (A[:, -2:] - lo) / np.maximum(hi - lo, 1e-9); img[onde] = TINTAS[d['tinta']](np.zeros((len(A), 3)), p, k, mais, qual); tem |= onde
    w = tem.reshape(T, 2, T, 2).sum((1, 3)); c = (img * tem[..., None]).reshape(T, 2, T, 2, 3).sum((1, 3)) / np.maximum(w, 1)[..., None]; r = espalha(c, w > 0); sai = os.path.join(SAI, 'kaya_ex_%s_cor.png' % peca); os.makedirs(SAI, exist_ok=True); Image.fromarray(np.clip(r[::-1] + 0.5, 0, 255).astype(np.uint8)).save(sai); print('[pinta] %s: %d%% usados' % (os.path.basename(sai), 100 * (w > 0).mean()))


if __name__ == '__main__':
    for nm in (sys.argv[1:] or [a + '_' + b for a in PALETAS for b in ('luvas', 'botas')]): pinta(nm)
