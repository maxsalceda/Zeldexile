"""Couro de vaqueiro: pinta as texturas das peças pela medida, não pela foto.

    python Tools/Kaya/vq_pinta.py [perneira] [gibao] [chapeu]        (Python do sistema: numpy e PIL)

Cada .npz traz, por ponto, medidas em metros (distância à beirada, comprimento ao longo dela, posição no corpo). Elas são
levadas a cada texel e o desenho sai delas: pespontos, costuras, bordados e o desgaste das quinas ficam no lugar certo em qualquer
tamanho e não têm emenda. Grava kaya_vq_<peça>_cor.png em Resources/Models/Skinned.
"""
import json
import os
import sys

import numpy as np
from PIL import Image

RAIZ = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
ENTRA = os.path.join(RAIZ, 'Builds', 'kaya', 'vaqueiro')
JOGO = os.environ.get('VQ_CORES') or os.path.join(RAIZ, 'Zeldexile', 'Assets', 'Zeldexile', 'Resources', 'Models', 'Skinned')
TAM = {'perneira': 2048, 'gibao': 2048, 'chapeu': 2048}
mm = 0.001
# Couro curtido no angico: puxa para o vermelho e é mais fundo do que a pele dele. No tom da pele, de longe, parecia nu; e as
# pernas são de couro ainda mais escuro, com a joelheira e a tira de fora no tom do gibão.
COURO = np.array((156, 84, 43.)); CLARO = np.array((181, 105, 57.)); FUNDO = np.array((114, 57, 30.)); ESCURO = np.array((84, 42, 26.)); RISCO = np.array((58, 28, 19.)); TRACO = np.array((30, 15, 12.))
PERNA = np.array((0.66, 0.62, 0.64))
PALHA = np.array((240, 208, 146.)); VERDE = np.array((38, 116, 110.)); LATAO = np.array((222, 170, 78.)); LATAO_E = np.array((146, 96, 40.)); LATAO_C = np.array((255, 226, 150.)); OSSO = np.array((236, 220, 188.)); OSSO_E = np.array((176, 146, 108.))


def sobe(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)


def faixa(x, meio, larg, macio=0.35 * mm):
    """1 dentro de uma linha de largura 'larg' em volta de x = meio."""
    return 1 - sobe(larg / 2 - macio, larg / 2 + macio, np.abs(x - meio))


def tinge(c, cor, a):
    return c + (np.asarray(cor) - c) * np.clip(a, 0, 1)[:, None]


def ruido(P, escala, semente=0):
    """Ruído de valor suave em 3D (P em metros, escala: metros por célula), de -1 a 1."""
    q = P / escala + 100.5 + semente * 17.3; i = np.floor(q).astype(np.int64); f = q - i; f = f * f * (3 - 2 * f); s = 0
    for dx in (0, 1):
        for dy in (0, 1):
            for dz in (0, 1):
                h = (i[:, 0] + dx) * 73856093 ^ (i[:, 1] + dy) * 19349663 ^ (i[:, 2] + dz) * 83492791 ^ (semente * 2654435 + 97); h = (h ^ (h >> 13)) * 1274126177 & 0x7fffffff
                s = s + (h / 0x3fffffff - 1) * (f[:, 0] if dx else 1 - f[:, 0]) * (f[:, 1] if dy else 1 - f[:, 1]) * (f[:, 2] if dz else 1 - f[:, 2])
    return s


def pesponto(c, d, s, onde, passo=6.4 * mm, comp=0.62, grosso=1.7 * mm, cor=PALHA):
    """Pontos de linha a 'onde' metros da beirada: sombra embaixo, linha em cima, furo nas pontas."""
    p = (s / passo) % 1.0; ao = np.abs(p - 0.5) * passo; de = d - onde; meia = comp * passo / 2 - grosso / 2
    r = np.hypot(np.maximum(ao - meia, 0), de)
    c = tinge(c, RISCO, 0.55 * (1 - sobe(grosso * 0.5, grosso * 1.35, np.hypot(np.maximum(ao - meia, 0), de - 0.35 * mm)))); c = tinge(c, cor, 1 - sobe(grosso * 0.5 - 0.3 * mm, grosso * 0.5 + 0.25 * mm, r))
    return tinge(c, np.asarray(cor) * 0.72, 0.6 * (1 - sobe(grosso * 0.5 - 0.3 * mm, grosso * 0.5 + 0.2 * mm, r)) * sobe(0, 0.6 * mm, de))


def estrela(x, y, r, pontas=8, dentro=0.44):
    """Distância com sinal (positiva dentro, em metros) a uma estrela de pontas alternadas, e o lado de cada faceta."""
    a = np.arctan2(x, y); passo = 2 * np.pi / pontas; k = np.round(a / passo); q = np.abs(a - k * passo); par = (k.astype(np.int64) % 2 == 0); R = np.where(par, r, r * 0.70); rho = np.hypot(x, y)
    px, py = rho * np.cos(q), rho * np.sin(q); v1 = np.stack([R, np.zeros_like(R)], 1); b = np.full(len(x), r * dentro); v2 = np.stack([b * np.cos(passo / 2), b * np.sin(passo / 2)], 1)
    e = v2 - v1; e /= np.linalg.norm(e, axis=1, keepdims=True); return -(e[:, 0] * (py - v1[:, 1]) - e[:, 1] * (px - v1[:, 0])) * np.sign(e[:, 0] * (0 - v1[:, 1]) - e[:, 1] * (0 - v1[:, 0])) * -1, (a - k * passo) > 0


def bordado_estrela(c, x, y, r, cor=PALHA, segunda=VERDE):
    """Roseta de vaqueiro: estrela de oito pontas aplicada, com facetas, num anel de pesponto."""
    d, lado = estrela(x, y, r); m = np.hypot(x, y) < r * 1.7
    if not m.any(): return c
    rho = np.hypot(x, y); c = tinge(c, RISCO, 0.55 * (1 - sobe(0, 1.6 * mm, -d)) * (d < 0)); den = sobe(-0.3 * mm, 0.3 * mm, d); base_ = np.where(lado[:, None], np.asarray(cor), np.asarray(cor) * np.array((0.80, 0.70, 0.60))); c = c + (base_ - c) * den[:, None]
    c = tinge(c, segunda, 1 - sobe(r * 0.20 - 0.3 * mm, r * 0.20 + 0.3 * mm, rho)); c = tinge(c, cor, 1 - sobe(r * 0.09 - 0.3 * mm, r * 0.09 + 0.3 * mm, rho))
    c = tinge(c, RISCO, 0.5 * faixa(rho, r * 1.20, 1.5 * mm)); return pesponto(c, rho, np.arctan2(x, y) * r * 1.32, r * 1.32, passo=2 * np.pi * r * 1.32 / 28, grosso=1.5 * mm, cor=cor) if True else c


def couro(P, tom=0.0):
    """Couro curtido: manchas largas e suaves, grão miúdo quase invisível, nada de ruído forte."""
    n = 0.62 * ruido(P, 0.060, 1) + 0.38 * ruido(P, 0.021, 2); c = COURO + (CLARO - COURO) * np.clip(n * 0.42 + tom, 0, 1)[:, None] + (FUNDO - COURO) * np.clip(-n * 0.42 - tom, 0, 1)[:, None]
    g = ruido(P, 0.0035, 3); return c * (1 + 0.022 * g)[:, None]


def beirada(c, d, forte=1.0):
    """A quina gasta clareia; logo depois do viés, a sombra dele."""
    c = tinge(c, FUNDO, 0.50 * forte * (1 - sobe(3 * mm, 15 * mm, d))); return tinge(c, RISCO, 0.55 * forte * (1 - sobe(2.6 * mm, 5.0 * mm, d)))


def vinco(c, x, y, x0, y0, comp, ang, grosso=2.0 * mm, forca=0.6, cor=ESCURO):
    """Um traço de dobra, grosso no meio e fino nas pontas."""
    ca, sa = np.cos(np.radians(ang)), np.sin(np.radians(ang)); u = (x - x0) * ca + (y - y0) * sa; v = -(x - x0) * sa + (y - y0) * ca - 0.10 * comp * ((2 * u / comp) ** 2 - 1); g = grosso * np.sqrt(np.clip(1 - (2 * u / comp) ** 2, 0, 1))
    return tinge(c, cor, forca * (1 - sobe(g * 0.5 - 0.3 * mm, g * 0.5 + 0.5 * mm, np.abs(v))) * (np.abs(u) < comp / 2))


# ---------------------------------------------------------------- as tintas de cada parte


def t_vies(c, p):
    v = p['uv'][:, 1]; m = np.abs(v - 0.5) * 2
    c = np.tile(ESCURO, (len(v), 1)) * (1 + 0.05 * ruido(np.stack([p['u_m'], v * 0.016, v * 0], 1), 0.010, 5))[:, None]; c = tinge(c, ESCURO * 1.42, 0.55 * faixa(m, 0.0, 0.7, 0.25)); r = (p['u_m'] / (7.5 * mm)) % 1
    c = tinge(c, RISCO, 0.55 * faixa(r, 0.5, 0.13, 0.05))                         # o viés é enrolado em tira: um risco a cada volta
    return tinge(c, TRACO, sobe(0.46, 0.62, m))                                   # e o traço por baixo dele: colado na pele, o contorno do jogo não aparece


def t_tira(c, p):
    v = np.abs(p['uv'][:, 1] - 0.5) * 2; c = np.tile(ESCURO * 1.18, (len(v), 1)); return tinge(c, FUNDO * 1.12, 0.6 * (1 - sobe(0.1, 0.7, v)))


def t_correinha(c, p):
    v = (p['uv'][:, 1] - 0.5) * 26 * mm; e = 12.6 * mm - np.abs(v); c = np.tile(ESCURO * 1.12, (len(v), 1)) * (1 + 0.05 * ruido(np.stack([p['s'], v, v * 0], 1), 0.020, 5))[:, None]
    c = tinge(c, FUNDO * 1.05, 0.5 * (1 - sobe(1 * mm, 6 * mm, np.abs(v)))); c = pesponto(c, e, p['s'], 2.8 * mm, passo=5.6 * mm, grosso=1.2 * mm); return tinge(c, TRACO, 1 - sobe(0.2 * mm, 1.3 * mm, e))


def t_metal(c, p):
    r = np.hypot(*(p['uv'] - 0.5).T) * 2; a = np.arctan2(p['uv'][:, 1] - 0.5, p['uv'][:, 0] - 0.5); c = np.tile(LATAO, (len(r), 1)); c = tinge(c, LATAO_C, 0.8 * (1 - sobe(0.2, 0.7, r)) * sobe(-0.2, 0.7, np.sin(a))); c = tinge(c, LATAO_E, sobe(0.60, 0.72, r) * (1 - sobe(0.78, 0.90, r)) * 0.8)
    return tinge(c, LATAO_E, sobe(0.93, 1.0, r) * 0.7)


def t_ilhos(c, p):
    c = t_metal(c, p); r = np.hypot(*(p['uv'] - 0.5).T) * 2; return tinge(c, RISCO * 0.8, 1 - sobe(0.40, 0.50, r))


def t_botao(c, p):
    r = np.hypot(*(p['uv'] - 0.5).T) * 2; c = np.tile(OSSO, (len(r), 1)); c = tinge(c, OSSO_E, sobe(0.35, 0.55, r) * (1 - sobe(0.62, 0.78, r)) * 0.7); return tinge(c, OSSO_E * 0.8, sobe(0.86, 1.0, r) * 0.8)


def t_fivela(c, p):
    x, y = (p['uv'] - 0.5).T; r = np.hypot(x, y) * 2; esc = 0.0165; c = np.tile(LATAO, (len(r), 1)); c = tinge(c, VERDE, 1 - sobe(0.70, 0.73, r)); X_, Y_ = x * 2 * esc, y * 2 * esc
    d, lado = estrela(X_, Y_, esc * 0.66, 8, 0.42); den = sobe(-0.15 * mm, 0.15 * mm, d); cor = np.where(lado[:, None], LATAO_C, LATAO); c = tinge(c, RISCO * 0.7, 0.6 * (1 - sobe(0, 0.6 * mm, -d)) * (d < 0) * (r < 0.72)); c = c + (cor - c) * den[:, None]
    c = tinge(c, LATAO_E, faixa(r, 0.735, 0.05, 0.02) * 0.9); c = tinge(c, LATAO_C, faixa(r, 0.84, 0.10, 0.04) * 0.7); return tinge(c, LATAO_E, sobe(0.95, 1.0, r) * 0.8)


def t_forro(c, p):
    return np.tile(ESCURO * 0.92, (len(c), 1)) * (1 + 0.05 * ruido(p['P'], 0.012, 7))[:, None]


def t_cinto(c, p):
    v = (p['uv'][:, 1] - 0.5) * 38 * mm; c = np.tile(ESCURO * 1.08, (len(v), 1)) * (1 + 0.06 * ruido(p['P'], 0.030, 5))[:, None]; e = 15 * mm - np.abs(v)
    s = p['s'] if 's' in p else p['u_m']; c = pesponto(c, e, s, 3.6 * mm, passo=6.6 * mm, grosso=1.4 * mm); c = tinge(c, TRACO, 1 - sobe(0.2 * mm, 1.5 * mm, e)); q = (s / 0.034) % 1 - 0.5; d = np.abs(q) * 0.034 + np.abs(v); return tinge(tinge(c, RISCO, 0.8 * faixa(d, 6.8 * mm, 1.4 * mm)), VERDE, 0.9 * (1 - sobe(3.6 * mm, 4.2 * mm, d)))


def t_fita(c, p):
    v = (p['uv'][:, 1] - 0.5) * 24 * mm; s = p['s']; c = np.tile(ESCURO * 1.05, (len(v), 1)); e = 8.8 * mm - np.abs(v); c = pesponto(c, e, s, 2.0 * mm, passo=5.6 * mm, grosso=1.2 * mm); q = (s / 0.0165) % 1 - 0.5; d = np.abs(q) * 0.0165 + np.abs(v)
    return tinge(tinge(c, RISCO, 0.8 * faixa(d, 5.0 * mm, 1.2 * mm)), PALHA * 0.94, 1 - sobe(2.5 * mm, 3.1 * mm, d))


def t_perna(c, p):
    g, z, f = p['g'], p['z'], p['fora']; dt, dp = p['d_topo'], p['d_pe']; c = couro(p['P'], 0.05) * PERNA; jx, jy, jo = p['jx'], p['jy'], p['joelho']
    atras = np.cos(np.radians(g - 180.0)); c = tinge(c, FUNDO * PERNA, 0.45 * sobe(0.2, 1.0, atras)); dentro = np.cos(np.radians(g - 270.0)); c = tinge(c, FUNDO * PERNA, 0.35 * sobe(0.3, 1.0, dentro))
    # dobras atrás do joelho e no peito do pé
    bx = np.radians(((g - 180 + 180) % 360) - 180) * 0.055
    for x0, z0, cp, an in ((0.004, 0.500, 0.074, 4), (-0.010, 0.478, 0.058, -9), (0.012, 0.524, 0.056, 13), (-0.004, 0.455, 0.038, 6)): c = vinco(c, bx, z, x0, z0, cp, an, cor=RISCO * 0.8)
    fx = np.radians(((g + 180) % 360) - 180) * 0.050
    for x0, z0, cp, an in ((0.006, 0.142, 0.054, 7), (-0.010, 0.126, 0.044, -8), (0.010, 0.164, 0.036, -5)): c = vinco(c, fx, z, x0, z0, cp, an, forca=0.5, cor=RISCO * 0.8)
    # costura de fora: a emenda das duas peles, coberta por uma tira, com pesponto dos dois lados
    alcance = sobe(0.0, 0.006, dt - 0.006); tira = faixa(f, 0, 21 * mm, 0.4 * mm) * alcance; c = tinge(c, COURO * 0.94, 0.92 * tira); c = tinge(c, RISCO, 0.75 * faixa(np.abs(f), 10.5 * mm, 1.5 * mm) * alcance)
    m = (np.abs(np.abs(f) - 7.6 * mm) < 3 * mm) & (dt > 0.012); c[m] = pesponto(c[m], np.abs(f[m]), z[m], 7.6 * mm, passo=6.6 * mm, grosso=1.4 * mm); m = z > 0.37; q = ((z - 0.37) / 0.040) % 1 - 0.5; d = np.abs(q) * 0.040 + np.abs(f) * 1.35; k = (m & (dt > 0.030)).astype(float); c = tinge(c, PALHA * 0.92, k * (1 - sobe(4.0 * mm, 4.7 * mm, d))); c = tinge(c, VERDE, k * (1 - sobe(1.7 * mm, 2.3 * mm, d)))
    # joelheira
    c = tinge(c, COURO, 0.90 * sobe(1 * mm, 3 * mm, jo)); c = tinge(c, FUNDO * PERNA, 0.55 * (1 - sobe(1 * mm, 7 * mm, -jo)) * (jo < 0)); m = np.abs(jo - 6 * mm) < 4 * mm; c[m] = pesponto(c[m], jo[m], p['s_joelho'][m], 6 * mm)
    m = np.hypot(jx, jy - 0.006) < 0.05; c[m] = bordado_estrela(c[m], jx[m], jy[m] - 0.006, 0.0215)
    # beiradas
    c = beirada(beirada(c, dt, 0.6), dp, 0.6); m = dt < 0.02; c[m] = pesponto(c[m], dt[m], p['s_topo'][m], 9.5 * mm); m = dp < 0.03; c[m] = pesponto(c[m], dp[m], p['s_pe'][m], 9.5 * mm); m = dp < 0.03; c[m] = tinge(c[m], RISCO, 0.6 * faixa(dp[m], 16.5 * mm, 1.3 * mm)); return c


def t_gibao(c, p):
    x, y, z = p['x'], p['y'], p['z']; d, s = p['d_borda'], p['s_borda']; c = couro(p['P'], 0.06 + 0.10 * sobe(1.10, 1.40, z)); dm = np.minimum(p['d_manga_E'], p['d_manga_D']); sm = np.where(p['d_manga_E'] < p['d_manga_D'], p['s_manga_E'], p['s_manga_D']); costas = y > np.interp(z, (1.0, 1.3, 1.45), (-0.02, 0.0, 0.02)); cv = np.where(x > 0, p['cava_E'], p['cava_D'])
    # os flancos e a axila, na sombra
    c = tinge(c, FUNDO, 0.38 * sobe(0.10, 0.155, np.abs(x)) * (1 - sobe(1.24, 1.34, z)) * (cv < 0))
    # capa do ombro: outro pedaço de couro, mais escuro, com pesponto junto da cava
    c = tinge(c, FUNDO, 0.42 * sobe(0, 1 * mm, cv)); ac = np.abs(cv); c = tinge(c, RISCO, 0.55 * (1 - sobe(1.6 * mm, 4.2 * mm, ac))); m = np.abs(ac - 7.5 * mm) < 4 * mm
    sc = np.arctan2(p['y'] - 0.035, p['z'] - 1.30) * 0.085; c[m] = pesponto(c[m], ac[m], sc[m], 7.5 * mm)
    # pala das costas e da frente: um recorte em ondas, aplicado
    onda = 0.0085 * np.abs(np.sin(x / 0.052 * np.pi)); hp = np.where(costas, 1.322 - onda + 0.010 * sobe(0.0, 0.05, np.abs(x)), 1.328 - onda + 0.12 * np.clip(np.abs(x) - 0.06, 0, 0.1)); dz = (z - hp) * 0.92; tr = (cv < 0) & (np.abs(x) < 0.2)
    c = tinge(c, CLARO, 0.55 * sobe(0, 1 * mm, dz) * tr); c = tinge(c, FUNDO, 0.60 * (1 - sobe(0, 7 * mm, -dz)) * (dz < 0) * tr); c = tinge(c, RISCO, 0.75 * faixa(dz, 0, 1.6 * mm) * tr); m = (np.abs(dz - 5 * mm) < 4 * mm) & tr; c[m] = pesponto(c[m], dz[m], x[m] * 1.05, 5 * mm)
    # roseta grande nas costas e uma de cada lado do peito
    m = costas & (np.hypot(x, z - 1.150) < 0.09); c[m] = bordado_estrela(c[m], x[m], z[m] - 1.150, 0.044)      # abaixo do medalhão da correia do escudo
    for sx in (-1, 1):
        m = ~costas & (np.hypot(x - sx * 0.083, z - 1.352) < 0.03); c[m] = bordado_estrela(c[m], x[m] - sx * 0.083, z[m] - 1.352, 0.0125)
    # bolso baixo de cada lado: só a boca, com pesponto e um botão pintado
    for sx in (-1, 1):
        u = (np.abs(x) - 0.088) * 1.12; v = z - (1.078 + 0.10 * u); m = ~costas & (x * sx > 0) & (np.abs(u) < 0.034) & (np.abs(v) < 0.02)
        if m.any(): c[m] = tinge(c[m], ESCURO * 1.1, 0.9 * (1 - sobe(5.0 * mm, 5.6 * mm, np.abs(v[m]))) * (1 - sobe(0.0300, 0.0306, np.abs(u[m])))); c[m] = tinge(c[m], RISCO, 0.85 * faixa(v[m], -5.4 * mm, 1.5 * mm) * (np.abs(u[m]) < 0.0304)); c[m] = pesponto(c[m], v[m], u[m] + 0.2, 1.6 * mm, passo=6.0 * mm, grosso=1.3 * mm) * (np.abs(u[m]) < 0.027)[:, None] + c[m] * (np.abs(u[m]) >= 0.027)[:, None]
    # costura do meio das costas, da pala à barra
    m = costas & (z < 1.090) & (np.abs(x) < 0.01); c[m] = tinge(c[m], RISCO, 0.7 * faixa(x[m], 0, 1.4 * mm)); c[m] = pesponto(c[m], np.abs(x[m]), z[m], 4.6 * mm, grosso=1.3 * mm)
    c = beirada(beirada(c, d), dm); m = d < 0.022; c[m] = pesponto(c[m], d[m], s[m], 9.5 * mm); m = dm < 0.02; c[m] = pesponto(c[m], dm[m], sm[m], 9.0 * mm); m = d < 0.03; c[m] = tinge(c[m], RISCO, 0.55 * faixa(d[m], 15.5 * mm, 1.2 * mm)); return c


def t_braco(c, p):
    t, g, f, dp, k = p['t'], p['g'], p['fora'], p['d_punho'], p['cotovelo']; c = couro(p['P'], -0.05); c = tinge(c, FUNDO, 0.40 * sobe(0.3, 1.0, np.cos(np.radians(g - 270.0)))); punho = dp < 0.0545
    # cotovelo: reforço oval atrás, dobras na frente
    bx = np.radians(((g - 180 + 180) % 360) - 180) * 0.042; do = 1 - np.hypot(bx / 0.030, k / 0.046); dd = do * 0.036; c = tinge(c, CLARO, 0.55 * sobe(0, 1 * mm, dd)); c = tinge(c, FUNDO, 0.55 * (1 - sobe(0, 6 * mm, -dd)) * (dd < 0)); c = tinge(c, RISCO, 0.8 * faixa(dd, 0, 1.6 * mm)); m = np.abs(dd - 5 * mm) < 4 * mm; c[m] = pesponto(c[m], dd[m], (np.arctan2(bx, k) * 0.036)[m], 5 * mm)
    fx = np.radians(((g + 180) % 360) - 180) * 0.042
    for x0, z0, cp, an in ((0.002, 0.002, 0.052, 5), (-0.006, -0.020, 0.040, -10), (0.008, 0.022, 0.040, 12)): c = vinco(c, fx, k, x0, z0, cp, an)
    # costura de fora, em zigue-zague de tira
    m = (np.abs(f) < 0.012) & ~punho & (t > 0.17); zz_ = np.abs(((t / 0.0135) % 2) - 1) * 0.0096 - 0.0048; c[m] = tinge(c[m], RISCO, 0.7 * faixa(f[m], 0, 1.5 * mm)); c[m] = tinge(c[m], RISCO, 0.6 * faixa(f[m] - zz_[m] - 0.4 * mm, 0, 3.0 * mm)); c[m] = tinge(c[m], PALHA * 0.95, faixa(f[m] - zz_[m], 0, 2.0 * mm))
    # punho virado
    c = np.where(punho[:, None], couro(p['P'], 0.05) * np.array((0.80, 0.76, 0.74)), c); c = tinge(c, RISCO, 0.6 * (1 - sobe(1.5 * mm, 4.5 * mm, np.abs(dp - 0.0545)))); m = punho; q = (np.radians(g) * 0.036 / 0.0285) % 1 - 0.5; d = np.abs(q) * 0.0285 + np.abs(dp - 0.0275); c[m] = tinge(c[m], PALHA * 0.94, 0.95 * faixa(d[m], 8.2 * mm, 1.8 * mm)); c[m] = tinge(c[m], VERDE, 1 - sobe(3.4 * mm, 4.0 * mm, d[m]))
    c = beirada(c, dp); m = dp < 0.02; sa = np.radians(g) * 0.036; c[m] = pesponto(c[m], dp[m], sa[m], 9 * mm, passo=2 * np.pi * 0.036 / 36); m = punho; c[m] = pesponto(c[m], dp[m], sa[m], 0.0465, passo=2 * np.pi * 0.036 / 36); return c


def t_copa(c, p):
    a, s, h, r = p['ang'], p['s'], p['h'], p['r']; aba = p['q'] > 0.5; c = couro(p['P'], np.where(aba, -0.02, 0.10)); a2 = ((a + np.pi) % (2 * np.pi)) - np.pi; base_ = np.abs(r) + np.abs(h)
    # copa de quatro gomos: as costuras fazem uma cruz a 45 graus da frente
    q = ((a - np.pi / 4) / (np.pi / 2)) % 1; q = (q - np.round(q)) * (np.pi / 2); rho = 0.105 * np.sin(np.clip(s / 0.135, 0, 1) * np.pi / 2); f = np.sin(q) * rho; m = ~aba & (np.abs(f) < 0.014); c[m] = tinge(c[m], RISCO, 0.75 * faixa(f[m], 0, 1.6 * mm)); c[m] = pesponto(c[m], np.abs(f[m]), s[m], 5.4 * mm, passo=6.6 * mm)
    c = tinge(c, FUNDO, 0.5 * ~aba * (1 - sobe(0.020, 0.052, h))); xa, ya = np.sin(a) * s, np.cos(a) * s; m = ~aba & (s < 0.075); c[m] = bordado_estrela(c[m], xa[m], ya[m], 0.032)
    # aba: sombra na base, duas voltas de pesponto e pontinhos de bordado entre elas
    larg = np.interp(np.degrees(np.abs(a2)), (0, 90, 180), (0.052, 0.062, 0.058)); db = larg - r; c = tinge(c, FUNDO, 0.55 * aba * (1 - sobe(0.002, 0.024, r))); sa = a * 0.155; volta = 2 * np.pi * 0.155
    m = aba; c[m] = beirada(c[m], np.maximum(db[m], 0)); c[m] = pesponto(c[m], r[m], sa[m], 0.042, passo=volta / 150); c[m] = pesponto(c[m], r[m], sa[m], 0.025, passo=volta / 150); qq = (sa / (volta / 44)) % 1 - 0.5; d = np.abs(qq) * (volta / 44) + np.abs(r - 0.0335); c[m] = tinge(c[m], PALHA * 0.93, 1 - sobe(3.4 * mm, 4.0 * mm, d[m])); c[m] = tinge(c[m], VERDE, 1 - sobe(1.4 * mm, 2.0 * mm, d[m])); return c


def t_aba_baixo(c, p):
    c = couro(p['P'], -0.35) * 0.80; r = p['r']; c = tinge(c, RISCO, 0.5 * (1 - sobe(-0.002, 0.022, r))); m = p['q'] < 2.5; c[m] = pesponto(c[m], r[m], (p['ang'] * 0.155)[m], 0.044, passo=2 * np.pi * 0.155 / 150, cor=PALHA * 0.8); return c


TINTAS = {k[2:]: v for k, v in globals().items() if k.startswith('t_') and callable(v)}
ESCALA_U = {'vies': 0.12, 'tira': 0.12, 'cinto': 0.62, 'fita': 0.36}


# ---------------------------------------------------------------- dos triângulos aos texels


def rasteriza(UV, V, T, folga=0.75):
    """UV (faces,3,2) em texels; V (faces,3,k): devolve o valor por texel e onde há face. Um texel de folga em volta."""
    A = np.zeros((T, T, V.shape[2]), np.float32); D = np.full((T, T), 1e9, np.float32); lo = np.floor(UV.min(1) - folga).astype(int); hi = np.ceil(UV.max(1) + folga).astype(int); lad = (hi - lo).max(1) + 1; o = np.argsort(lad)
    for ini in range(0, len(o), 6000):
        f = o[ini:ini + 6000]; k = int(lad[f].max()); gy, gx = np.mgrid[0:k, 0:k]; px = lo[f, 0][:, None] + gx.ravel()[None]; py = lo[f, 1][:, None] + gy.ravel()[None]; a, b, c = UV[f, 0], UV[f, 1], UV[f, 2]; det = (b[:, 0] - a[:, 0]) * (c[:, 1] - a[:, 1]) - (b[:, 1] - a[:, 1]) * (c[:, 0] - a[:, 0]); ok = np.abs(det) > 1e-9; det = np.where(ok, det, 1); x = px + 0.5; y = py + 0.5
        w1 = ((x - a[:, :1]) * (c[:, 1:] - a[:, 1:]) - (y - a[:, 1:]) * (c[:, :1] - a[:, :1])) / det[:, None]; w2 = ((b[:, :1] - a[:, :1]) * (y - a[:, 1:]) - (b[:, 1:] - a[:, 1:]) * (x - a[:, :1])) / det[:, None]; w = np.stack([1 - w1 - w2, w1, w2], 2); fora = np.maximum(-w.min(2), 0); tam = np.sqrt(np.abs(det))[:, None]; dist = fora * tam
        m = (dist < folga) & ok[:, None] & (px >= 0) & (py >= 0) & (px < T) & (py < T); i, j = np.nonzero(m); w = np.clip(w[i, j], 0, 1); w /= w.sum(1, keepdims=True); val = np.einsum('ij,ijk->ik', w, V[f][i]); yy, xx, dd = py[i, j], px[i, j], dist[i, j]; q = np.lexsort((-dd,)); yy, xx, dd, val = yy[q], xx[q], dd[q], val[q]      # a de menor distância fica por último
        melhor = dd <= D[yy, xx]; yy, xx, dd, val = yy[melhor], xx[melhor], dd[melhor], val[melhor]; A[yy, xx] = val; D[yy, xx] = dd
    return A, D < 1e8


def espalha(img, tem):
    """Preenche o que nenhuma face usa com a cor da ilha mais próxima (pirâmide de médias)."""
    c = [np.where(tem[..., None], img, 0).astype(np.float64)]; w = [tem.astype(np.float64)]
    while c[-1].shape[0] > 1:
        a, b = c[-1], w[-1]; h = a.shape[0] // 2; c.append(a.reshape(h, 2, h, 2, 3).sum((1, 3))); w.append(b.reshape(h, 2, h, 2).sum((1, 3)))
    r = c[-1] / np.maximum(w[-1], 1e-9)[..., None]
    for a, b in zip(c[-2::-1], w[-2::-1]): r = np.repeat(np.repeat(r, 2, 0), 2, 1); r = np.where((b > 0)[..., None], a / np.maximum(b, 1e-9)[..., None], r)
    return r


def pinta(peca):
    z = np.load(os.path.join(ENTRA, peca + '.npz')); partes = json.loads(str(z['partes'])); T = TAM[peca] * 2; img = np.zeros((T, T, 3), np.float32); tem = np.zeros((T, T), bool)
    # o que divide a mesma área da textura (as duas pernas, o forro) é pintado uma vez só; o forro usa a cor do próprio couro
    feito = set()
    for i, d in enumerate(partes):
        if d['tinta'] in ('pano', 'forro'): continue
        chave = d['nome'][:-2] if d['nome'].startswith(('perna_', 'braco_')) else None
        if d['nome'].startswith('ilhos_'): d['tinta'] = 'ilhos'
        if d['nome'].startswith('tira_'): d['tinta'] = 'correinha'
        if chave in feito: continue
        if chave: feito.add(chave)
        X, F, UV = z['%d|X' % i], z['%d|F' % i], z['%d|UV' % i]; campos = d['campos']; nomes = ['x_', 'y_', 'z_'] + campos; V = np.concatenate([X] + [z['%d|c|%s' % (i, k)][:, None] for k in campos], 1).astype(np.float64); Vf = V[F]
        for k, per in (('g', 360.0), ('ang', 2 * np.pi)):              # ângulos que dão a volta, e comprimentos que recomeçam
            if k in campos: q = nomes.index(k); a = Vf[:, :, q]; m = a.max(1) - a.min(1) > per / 2; a[m] = np.where(a[m] < per / 2, a[m] + per, a[m]); Vf[:, :, q] = a
        for k in ('fora', 'jx'):                                      # do lado oposto a medida pula de um extremo ao outro: no triângulo do pulo vale o mesmo lado, e não o meio
            if k in campos: q = nomes.index(k); a = Vf[:, :, q]; m = a.max(1) - a.min(1) > 0.10; a[m] = np.abs(a[m]); Vf[:, :, q] = a
        for q, k in enumerate(nomes):
            if k.startswith('s_') or k == 's': a = Vf[:, :, q]; total = np.nanmax(a); m = a.max(1) - a.min(1) > total * 0.5; a[m] = np.where(a[m] < total * 0.5, a[m] + total, a[m]); Vf[:, :, q] = a
        A, onde = rasteriza(UV * T, np.concatenate([Vf, UV], 2), T); A = A[onde].astype(np.float64); p = {k: A[:, q] for q, k in enumerate(nomes)}; p['P'] = A[:, :3]; p['uv'] = A[:, -2:]
        if d['tinta'] in ('vies', 'tira', 'cinto', 'fita', 'metal', 'botao', 'fivela', 'ilhos', 'correinha'):        # volta às medidas da própria parte: 0 a 1
            lo, hi = UV.reshape(-1, 2).min(0), UV.reshape(-1, 2).max(0); p['uv'] = (p['uv'] - lo) / np.maximum(hi - lo, 1e-9); p['u_m'] = p['uv'][:, 0] * ESCALA_U.get(d['tinta'], 0.03)
        img[onde] = TINTAS[d['tinta']](np.zeros((len(A), 3)), p); tem |= onde
    # pintada no dobro e reduzida: as linhas finas saem limpas
    h = T // 2; w = tem.reshape(h, 2, h, 2).sum((1, 3)); c = (img * tem[..., None]).reshape(h, 2, h, 2, 3).sum((1, 3)) / np.maximum(w, 1)[..., None]; r = espalha(c, w > 0)
    sai = os.path.join(JOGO, 'kaya_vq_%s_cor.png' % peca); Image.fromarray(np.clip(r[::-1] + 0.5, 0, 255).astype(np.uint8)).save(sai); print('[pinta] %s: %d%% usados' % (os.path.basename(sai), 100 * (w > 0).mean()))


if __name__ == '__main__':
    for nm in (sys.argv[1:] or ['perneira', 'gibao', 'chapeu']): pinta(nm)
