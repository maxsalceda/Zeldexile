"""Etapa 51g: pinta a anatomia do tronco, dos braços e das pernas (o desenho que aparece quando ele tira a roupa).

  python Tools/Kaya/k51g_pinta_corpo.py        (Python do sistema, ~20 s)
Lê k51f_corpo.npz (a pele no repouso, com o relevo) e saida/bordas/kaya_corpo_cor.png (k51e). Grava
saida/bordas/kaya_corpo_cor_traco.png, que o k54 usa no lugar da outra.

Duas camadas, as duas presas ao corpo e não à luz:
  tom    onde a superfície afunda (o vão entre dois músculos), um pouco mais quente e escuro; vem medido do relevo;
  traço  curvas em milímetros nas dobras que um desenhista marcaria, finas nas pontas, na cor da pele escurecida.
"""
import os
import sys
import time
from multiprocessing import Pool

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
RAIZ = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
sys.path.insert(0, os.path.join(RAIZ, 'Tools'))
import umbigo  # noqa: E402
SAI = os.path.join(RAIZ, 'Builds', 'kaya'); BORDAS = os.path.join(SAI, 'saida', 'bordas')
TOM = np.array([0.885, 0.770, 0.725]); TRACO = np.array([0.700, 0.520, 0.470]); MAMILO = np.array([0.800, 0.640, 0.590])

# (vista, pontos, meia largura em mm, força). Vistas: F frente e C costas em (|x|, z); L de lado em (y, z), só no braço.
# Nos dois lados do corpo, a não ser que a curva comece em x = 0.
LINHAS = [
    # peitoral: a borda de fora e a de baixo, e o vão com o ombro
    ('F', [(163, 1322), (157, 1297), (146, 1276), (128, 1260), (107, 1252), (86, 1252), (66, 1258)], 1.25, 0.80),
    ('F', [(158, 1348), (149, 1366), (134, 1387), (118, 1402)], 0.80, 0.38),
    # esterno, linha do meio e os gomos do abdômen
    ('F', [(0, 1396), (0, 1370), (0, 1340)], 0.75, 0.34),
    ('F', [(0, 1312), (0, 1290), (0, 1268)], 1.00, 0.55),
    ('F', [(0, 1212), (0, 1180), (0, 1140), (0, 1100)], 0.95, 0.55),
    ('F', [(7, 1158), (26, 1164), (46, 1161), (62, 1152)], 0.80, 0.42),
    ('F', [(9, 1090), (28, 1088), (48, 1088), (64, 1091)], 0.80, 0.42),
    ('F', [(86, 1190), (83, 1160), (79, 1128), (75, 1094), (74, 1066)], 0.95, 0.46),
    # a borda da bacia, que entra no calção
    ('F', [(122, 1066), (111, 1050), (97, 1036), (82, 1024)], 1.05, 0.55),
    # serrátil: três dedos nas costelas
    ('F', [(139, 1234), (130, 1222), (121, 1217)], 0.80, 0.36),
    ('F', [(134, 1206), (125, 1194), (116, 1190)], 0.80, 0.34),
    ('F', [(131, 1178), (122, 1167), (114, 1163)], 0.75, 0.28),
    # clavículas e o V do pescoço
    ('F', [(17, 1407), (40, 1410), (68, 1412), (96, 1420), (120, 1431)], 1.05, 0.52),
    ('F', [(9, 1420), (18, 1437), (28, 1458)], 0.80, 0.34),
    # joelho de frente: a patela e a barriga de dentro da coxa
    ('F', [(70, 462), (84, 449), (98, 446), (112, 452)], 1.00, 0.50),
    ('F', [(62, 530), (61, 506), (68, 480)], 0.95, 0.42),
    ('F', [(126, 520), (129, 500), (123, 478)], 0.80, 0.34),
    # costas: coluna, escápulas, a cintura
    ('C', [(0, 1432), (0, 1395), (0, 1355)], 0.85, 0.40),
    ('C', [(0, 1318), (0, 1240), (0, 1150), (0, 1062)], 1.10, 0.55),
    ('C', [(78, 1384), (69, 1356), (65, 1328), (69, 1306), (82, 1293), (100, 1290)], 1.05, 0.50),
    ('C', [(150, 1262), (141, 1236), (131, 1212)], 0.80, 0.32),
    ('C', [(97, 1132), (85, 1100), (74, 1070), (66, 1042)], 0.90, 0.36),
    # atrás do joelho, a panturrilha e o tendão
    ('C', [(66, 498), (84, 493), (102, 494), (118, 500)], 0.95, 0.46),
    ('C', [(66, 300), (78, 282), (90, 276)], 0.90, 0.36), ('C', [(122, 312), (112, 288), (101, 279)], 0.90, 0.36),
    ('C', [(93, 420), (92, 380), (93, 340)], 0.75, 0.26),
    # braço: a ponta do deltoide, de lado; a dobra do cotovelo, de frente
    ('L', [(52, 1330), (33, 1314), (12, 1309), (-8, 1314), (-22, 1330)], 0.95, 0.46),
    ('F', [(247, 1171), (259, 1159), (273, 1155)], 0.95, 0.50),
    ('C', [(254, 1196), (263, 1180), (276, 1176)], 0.90, 0.42),
]


def sobe(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def curva(pts, n=16):
    p = np.array(pts, float); p = np.vstack([2 * p[0] - p[1], p, 2 * p[-1] - p[-2]]); t = np.linspace(0, 1, n, endpoint=False)[:, None]
    return np.vstack([0.5 * (2 * p[i] + (p[i + 1] - p[i - 1]) * t + (2 * p[i - 1] - 5 * p[i] + 4 * p[i + 1] - p[i + 2]) * t ** 2
                             + (3 * p[i] - p[i - 1] - 3 * p[i + 1] + p[i + 2]) * t ** 3) for i in range(1, len(p) - 2)] + [p[-2][None]])


def pinta(a):
    """Cor de cada ponto: pele (0..255), posição (mm), normal, concavidades fina e média (mm)."""
    pele, p, n, fina, media = a
    n = n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)
    x, y, z = np.abs(p[:, 0]), p[:, 1], p[:, 2]
    braco = sobe(160, 176, x)
    # o tom: no pescoço o vão é fundo demais e viraria mancha; no calção o relevo é da costura
    onde = (1 - 0.72 * sobe(1395, 1425, z)) * (1 - sobe(1425, 1448, z)) * (1 - sobe(540, 640, z) * (1 - sobe(1030, 1090, z)) * (1 - braco))
    vao = (0.55 * (1 - np.exp(-np.maximum(fina, 0) / 1.5)) + 0.45 * (1 - np.exp(-np.maximum(media, 0) / 5.0))) * onde
    cor = pele * (1 - (1 - TOM) * (0.66 * vao)[:, None])
    # mamilos (o umbigo vem no fim, por cima dos traços): os da arte original eram manchas de tamanhos diferentes
    f = sobe(0.1, 0.3, -n[:, 1])
    m = np.hypot((x - 106) / 9.0, (z - 1279) / 7.2)
    cor = cor * (1 - (1 - MAMILO) * ((1 - sobe(0.86, 1.06, m)) * f)[:, None])
    bico = np.hypot((x - 106) / 2.9, (z - 1279) / 2.6)
    cor = cor * (1 - (1 - MAMILO) * (0.7 * (1 - sobe(0.8, 1.2, bico)) * f)[:, None])
    traco = np.zeros(len(p)); halo = np.zeros(len(p))
    for vista, pontos, meia, forca in LINHAS:
        c = curva(pontos); meio = pontos[0][0] == 0 and vista != 'L'
        q = np.stack([y if vista == 'L' else (p[:, 0] if meio else x), z], 1)
        lado = f if vista == 'F' else sobe(0.1, 0.3, n[:, 1]) if vista == 'C' else sobe(0.25, 0.5, n[:, 0] * np.sign(p[:, 0])) * braco
        perto = (q[:, 0] > c[:, 0].min() - 10) & (q[:, 0] < c[:, 0].max() + 10) & (z > c[:, 1].min() - 10) & (z < c[:, 1].max() + 10) & (lado > 0)
        if not perto.any():
            continue
        # distância aos trechos da curva, não aos pontos dela: onde eles ficam longe um do outro o traço virava pontilhado
        ab = c[1:] - c[:-1]; ap = q[perto][:, None] - c[None, :-1]; s = np.clip((ap * ab).sum(2) / np.maximum((ab ** 2).sum(1), 1e-9), 0, 1)
        d = np.linalg.norm(ap - s[..., None] * ab, axis=2); k = d.argmin(1); d = d.min(1); t = (k + s[np.arange(len(k)), k]) / (len(c) - 1)
        w = meia * np.minimum(1, 4.6 * t * (1 - t) + 0.10)
        traco[perto] = np.maximum(traco[perto], forca * lado[perto] * np.clip((w + 0.40 - d) / 0.80, 0, 1))
        halo[perto] = np.maximum(halo[perto], forca * lado[perto] * np.minimum(1, 4 * t * (1 - t)) * (1 - sobe(0.5, 7.0, d)))
    cor = cor * (1 - (1 - TOM) * (0.55 * halo)[:, None])
    return cor * (1 - (1 - TRACO) * traco[:, None])


if __name__ == '__main__':
    from PIL import Image
    from k51c_pinta_maos import texels
    t0 = time.time(); z = np.load(os.path.join(SAI, 'k51f_corpo.npz')); m = z['mat'] == 0
    uv = z['uv'][m].astype(float); p = z['p'][m].astype(float) * 1000
    extra = np.concatenate([z['n'][m], z['fina'][m][..., None], z['media'][m][..., None]], 2).astype(float)
    img = np.asarray(Image.open(os.path.join(BORDAS, 'kaya_corpo_cor.png')).convert('RGB')).astype(float); T = len(img)
    plano = img[::-1].reshape(-1, 3).copy()
    with Pool(12) as pool:
        b = pool.starmap(texels, [(uv[i::24], p[i::24], extra[i::24], T) for i in range(24)])
        ids = np.concatenate([q[0] for q in b]); pos = np.concatenate([q[1] for q in b]); ex = np.concatenate([q[2] for q in b])
        ids, prim = np.unique(ids, return_index=True); pos, ex = pos[prim], ex[prim]
        cor = plano[ids]; pele = (cor[:, 0] > cor[:, 2] + 18) | (pos[:, 2] > 1003)       # o resto é o calção
        geral = np.median(cor[pele & (pos[:, 2] < 1400) & (pos[:, 2] > 150)], axis=0)
        # a pele do corpo é de um tom só: sai o que restou de risco e mancha da arte original (não perto do rosto)
        liso = (sobe(1475, 1440, pos[:, 2]) * sobe(108, 130, pos[:, 2]))[:, None]
        base = cor * (1 - liso) + geral * liso
        base = np.where(pele[:, None], base, cor)
        corte = np.array_split(np.nonzero(pele)[0], 96)
        novo = np.concatenate(pool.map(pinta, [(base[c], pos[c], ex[c, :3], ex[c, 3], ex[c, 4]) for c in corte]))
    base[pele] = novo; plano[ids] = base
    plano = umbigo.pinta(plano.reshape(T, T, 3)[::-1], umbigo.afim(p.reshape(-1, 3) / 1000, uv.reshape(-1, 2), 'kaya'), 'kaya')
    Image.fromarray(np.clip(np.rint(plano), 0, 255).astype(np.uint8)).save(os.path.join(BORDAS, 'kaya_corpo_cor_traco.png'))
    print('[k51g] %d texels de pele, tom %s (%.0f s)' % (pele.sum(), np.round(geral), time.time() - t0))
