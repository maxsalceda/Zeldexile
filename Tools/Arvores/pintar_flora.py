"""Pinta as folhas das especies novas do Vale Inicial (python pintar_flora.py [pasta de saida]).

copas_b.png  4096x2048, quatro colunas por duas linhas, dois ramos por tipo. Linha de baixo: florada, florada
             (cachos de flores de cinco petalas: ipes, jacaranda, quaresmeira, flamboyant), folha fina, folha fina
             (foliolos miudos). Linha de cima: palmada, palmada (folha em mao aberta da embauba), fios, fios (os
             ramos pendentes do chorao, pintados de baixo para cima).
palmas.png   2048x1024, tiras em pe de 256x1024: fronde de coqueiro, outra mais rala, fronde fina da jucara, fronde
             de samambaiacu; depois um quadro de 512 com o leque do buriti (em cima) e o ramo de bambu (em baixo);
             por fim duas folhas de bananeira, a segunda rasgada pelo vento.
Sao dados, nao cor, como em pintar_texturas.py: R = tom, G = luz fina, B = sorteio por folha, A = recorte.
"""
import os
import sys
import numpy as np
from pintar_texturas import Canvas, N, smooth, spray, save
import pintar_texturas


def bloom(seed, flower=0.062, leaves=0.2):
    """Ramo em leque coberto de cachos: cada flor sao cinco petalas largas em volta de um miolo fundo."""
    rng = np.random.default_rng(seed)
    c = Canvas()
    root = np.array([N * 0.5, N * 0.03])
    shoots = []

    def grow(a, ang, length, bend, level):
        n = max(3, int(length / (N * 0.07)))
        pts, p, g = [], np.array(a, float), ang
        for i in range(n + 1):
            pts.append((p.copy(), g))
            g += bend / n + rng.uniform(-0.07, 0.07)
            p = p + length / n * np.array([np.cos(g), np.sin(g)])
        shoots.append((level, pts))
        return pts

    arms = 5
    for i in range(arms):
        k = i / (arms - 1) * 2 - 1 + rng.uniform(-0.12, 0.12)
        arm = grow(root, np.pi / 2 - k * 0.86, N * (0.80 - 0.24 * abs(k)) * rng.uniform(0.9, 1.03), k * 0.25, 0)
        for j in range(2, len(arm) - 1, 2):
            p, g = arm[j]
            t = j / len(arm)
            for side in (-1, 1):
                if rng.uniform() < 0.2:
                    continue
                grow(p, g + side * rng.uniform(0.55, 0.95), N * 0.20 * (1.15 - 0.6 * t) * rng.uniform(0.75, 1.2), -side * rng.uniform(0.0, 0.5), 1)
    for level, pts in shoots:
        for (p, _), (q, _) in zip(pts, pts[1:]):
            c.twig(p, q, 8 - 4 * level, 6 - 3 * level, 0.16)

    spots = []
    for level, pts in shoots:
        for q, (p, g) in enumerate(pts):
            t = q / (len(pts) - 1)
            if level == 0 and t < 0.28:
                continue
            for _ in range(2 if t > 0.5 else 1):
                at = p + rng.normal(0, N * 0.022, 2)
                spots.append((rng.uniform() + 0.5 * t, at, g))
    F = flower * N
    for depth, at, g in sorted(spots, key=lambda e: e[0]):
        if rng.uniform() < leaves:
            # Uma folha nova entre as flores: da escala e quebra a massa.
            ang = g + rng.uniform(-1.0, 1.0)
            c.leaf(at, ang, F * 1.5, F * 0.34, 0.30 + rng.uniform(-0.04, 0.04), rng.uniform() * 0.3, rng.uniform(-0.15, 0.15), 0.1, 3, 0.2)
            continue
        size = F * rng.uniform(0.8, 1.2)
        near = np.clip(depth / 1.5, 0, 1)
        tone = 0.40 + 0.20 * near + rng.uniform(-0.03, 0.03)
        rnd = 0.35 + rng.uniform() * 0.65
        turn = rng.uniform(0, 6.28)
        c.shade(at - np.array([0, size * 0.25]), size * 1.5, 0.22)
        for k in range(5):
            a = turn + k * 1.2566 + rng.uniform(-0.1, 0.1)
            c.leaf(at + size * 0.12 * np.array([np.cos(a), np.sin(a)]), a, size * rng.uniform(0.9, 1.08), size * 0.36, tone + 0.03 * np.sin(a), rnd, 0.0, 1.0, 0, 0.5)
        # O miolo afunda: e ele que faz as cinco petalas se lerem como flor.
        c.shade(at, size * 0.42, 0.55)
    return c.done()


def palmate(seed):
    """Folhas grandes em mao aberta, cada uma no seu cabo comprido, como as da embauba."""
    rng = np.random.default_rng(seed)
    c = Canvas()
    root = np.array([N * 0.5, N * 0.03])
    hubs = [(0.50, 0.70, 0.26), (0.24, 0.46, 0.20), (0.77, 0.47, 0.21), (0.36, 0.20, 0.15), (0.67, 0.22, 0.15)]
    order = sorted(range(len(hubs)), key=lambda i: -hubs[i][1] if i else 9)
    for i in order[::-1]:
        x, y, r = hubs[i]
        hub = np.array([N * (x + rng.uniform(-0.03, 0.03)), N * (y + rng.uniform(-0.03, 0.03))])
        c.twig(root, hub, 9, 5, 0.22)
    for n, i in enumerate(order[::-1]):
        x, y, r = hubs[i]
        hub = np.array([N * x, N * y])
        R = r * N * rng.uniform(0.92, 1.06)
        base = np.arctan2(*(hub - root)[::-1])
        lobes = 9
        tone = 0.36 + 0.05 * n + rng.uniform(-0.03, 0.03)
        rnd = rng.uniform()
        c.shade(hub - np.array([0, R * 0.2]), R * 1.25, 0.3)
        for k in range(lobes):
            f = k / (lobes - 1) * 2 - 1
            a = base + f * 2.5
            length = R * (1.0 - 0.36 * abs(f) ** 1.5) * rng.uniform(0.92, 1.05)
            c.leaf(hub, a, length, length * 0.21, tone + 0.05 * np.cos(a - base), rnd, rng.uniform(-0.05, 0.05), 0.35, 7, 0.25)
        c.shade(hub, R * 0.16, 0.35)
    return c.done()


def strands(seed):
    """Fios pendentes do chorao, pintados de baixo (onde prendem) para cima (a ponta solta)."""
    rng = np.random.default_rng(seed)
    c = Canvas()
    count = 11
    for i in rng.permutation(count):
        x = N * (0.09 + 0.82 * (i + rng.uniform(-0.3, 0.3)) / (count - 1))
        length = N * rng.uniform(0.62, 0.95)
        steps = int(length / (N * 0.028))
        p = np.array([x, N * 0.02])
        g = np.pi / 2 + rng.uniform(-0.08, 0.08)
        phase, wave = rng.uniform(0, 6.28), rng.uniform(0.02, 0.05)
        tone0 = 0.32 + rng.uniform(-0.04, 0.10)
        for s in range(steps):
            t = s / steps
            g2 = np.pi / 2 + wave * 4 * np.sin(phase + t * 7.0)
            q = p + length / steps * np.array([np.cos(g2), np.sin(g2)])
            c.twig(p, q, 3.2 - 1.6 * t, 3.0 - 1.6 * t, 0.2)
            for side in (-1, 1):
                if rng.uniform() < 0.12:
                    continue
                a = g2 + side * rng.uniform(0.28, 0.6)
                size = N * 0.058 * rng.uniform(0.8, 1.2) * (1 - 0.3 * t)
                c.leaf(p + (q - p) * rng.uniform(0, 1), a, size, size * 0.13, tone0 + 0.14 * t + rng.uniform(-0.04, 0.04), rng.uniform(), side * 0.12, 0.0, 0, 0.2)
            p = q
    return c.done()


def frond(seed, pairs, reach, width, ragged, droop, base=0.10):
    """Fronde em pena numa tira em pe: a raque sobe pelo meio, os foliolos saem aos pares e caem para a ponta."""
    rng = np.random.default_rng(seed)
    c = Canvas()
    x0 = N * 0.5
    y0, y1 = N * 0.015, N * 0.985
    sway = rng.uniform(-1, 1)
    def spine(t):
        return np.array([x0 + N * 0.012 * np.sin(t * 3.0 + sway), y0 + (y1 - y0) * t])
    for i in range(48):
        c.twig(spine(i / 48), spine((i + 1) / 48), 9 - 7.5 * i / 48, 9 - 7.5 * (i + 1) / 48, 0.24)
    items = []
    for i in range(pairs):
        t = base + (1 - base) * (i + 0.5) / pairs
        prof = np.sin(np.pi * min(1.0, t * 1.04) ** 0.8) ** 0.75 * (1 - 0.2 * t) + 0.1 * (1 - t)
        for side in (-1, 1):
            if rng.uniform() < ragged:
                continue
            length = N * reach * prof * rng.uniform(0.86, 1.06)
            # Abertos na base, quase ao longo da raque na ponta.
            ang = np.pi / 2 - side * (1.22 - 0.72 * t + rng.uniform(-0.07, 0.07))
            items.append((rng.uniform() + (0.3 if side > 0 else 0), spine(t + rng.uniform(-0.004, 0.004)), ang, length, side, t))
    for d, p, ang, length, side, t in sorted(items, key=lambda e: e[0]):
        tone = 0.34 + 0.12 * (d % 1) + (0.07 if side > 0 else -0.03) + rng.uniform(-0.03, 0.03)
        c.leaf(p, ang, length, N * width * rng.uniform(0.85, 1.15), tone, rng.uniform(), -side * droop * rng.uniform(0.6, 1.3), 0.0, 0, 0.35)
    tip = spine(1.0)
    c.leaf(spine(0.93), np.pi / 2, N * 0.06, N * width, 0.42, rng.uniform(), 0, 0, 0, 0.3)
    return c.done()


def fern(seed):
    """Fronde de samambaiacu: cada pena e uma pequena fronde, o conjunto afina ate a ponta enrolada."""
    rng = np.random.default_rng(seed)
    c = Canvas()
    x0, y0, y1 = N * 0.5, N * 0.015, N * 0.985
    def spine(t):
        return np.array([x0, y0 + (y1 - y0) * t])
    for i in range(40):
        c.twig(spine(i / 40), spine((i + 1) / 40), 7 - 5.5 * i / 40, 7 - 5.5 * (i + 1) / 40, 0.2)
    pinnae = 26
    for i in range(pinnae):
        t = 0.14 + 0.86 * (i + 0.5) / pinnae
        prof = np.sin(np.pi * min(1.0, t * 1.02) ** 0.55) ** 0.8 * (1 - 0.35 * t) + 0.05
        for side in (-1, 1):
            length = N * 0.118 * prof * rng.uniform(0.92, 1.05)
            ang = np.pi / 2 - side * (1.30 - 0.55 * t)
            p = spine(t)
            d = np.array([np.cos(ang), np.sin(ang)])
            c.twig(p, p + d * length, 2.6, 1.2, 0.22)
            n = max(3, int(length / (N * 0.0125)))
            tone = 0.36 + (0.07 if side > 0 else -0.02) + rng.uniform(-0.03, 0.03)
            for k in range(n):
                f = (k + 0.5) / n
                size = N * 0.027 * (1 - 0.6 * f) * (0.7 + 0.5 * prof)
                for s2 in (-1, 1):
                    c.leaf(p + d * length * f, ang + s2 * 1.05, size, size * 0.30, tone + 0.10 * f + rng.uniform(-0.03, 0.03), rng.uniform(), 0, 0.5, 0, 0.2)
    return c.done()


def banana(seed, torn):
    """Uma folha inteira de bananeira; a segunda vem rasgada em tiras pelo vento, ate a nervura."""
    rng = np.random.default_rng(seed)
    c = Canvas()
    root = np.array([N * 0.5, N * 0.02])
    c.twig(root, root + np.array([0, N * 0.10]), 12, 9, 0.3)
    c.leaf(root + np.array([0, N * 0.06]), np.pi / 2, N * 0.915, N * 0.112, 0.44, 0.5, 0.0, 0.75, 46, 0.5)
    d = c.d
    yy, xx = np.mgrid[0:N, 0:N].astype(np.float32)
    # A nervura central clara e as metades em tons diferentes.
    mid = np.exp(-((xx - N * 0.5) / (N * 0.006)) ** 2)
    d[..., 1] = np.clip(d[..., 1] + 0.8 * mid * d[..., 3], 0, 1)
    d[..., 0] += 0.05 * np.sign(xx - N * 0.5) * d[..., 3]
    d[..., 2] = np.where(d[..., 3] > 0, (np.floor(yy / (N * 0.045)) * 0.37 + (xx > N * 0.5) * 0.5) % 1.0, d[..., 2])
    for k in range(torn):
        y = N * rng.uniform(0.16, 0.92)
        side = rng.choice((-1, 1))
        deep = rng.uniform(0.45, 0.97)
        slope = rng.uniform(0.25, 0.5)
        gap = N * rng.uniform(0.004, 0.011)
        off = np.abs(xx - N * 0.5)
        line = np.abs(yy - (y + slope * off)) - gap * (off / (N * 0.11))
        cut = (line < 0) & (np.sign(xx - N * 0.5) == side) & (off > N * 0.11 * (1 - deep))
        d[..., 3] = np.where(cut, 0, d[..., 3])
    return c.done()


def fan(seed):
    """Leque do buriti: segmentos unidos ate o meio, pontas soltas, um cabo comprido vindo de baixo."""
    rng = np.random.default_rng(seed)
    c = Canvas()
    hub = np.array([N * 0.5, N * 0.46])
    c.twig(np.array([N * 0.5, N * 0.02]), hub, 13, 10, 0.26)
    segs = 30
    order = rng.permutation(segs)
    for i in order:
        f = i / (segs - 1) * 2 - 1
        a = np.pi / 2 + f * 2.62
        length = N * (0.455 - 0.07 * abs(f) ** 2) * rng.uniform(0.95, 1.03)
        tone = 0.37 + 0.09 * np.cos(f * 2.2) + rng.uniform(-0.04, 0.04)
        c.leaf(hub, a, length, N * 0.036, tone, rng.uniform(), rng.uniform(-0.03, 0.03) + (0.05 * f if abs(f) > 0.6 else 0), 0.0, 0, 0.45)
    c.shade(hub, N * 0.05, 0.4)
    return c.done()


def half(a):
    """Reduz um quadro de 1024 para 512."""
    return a.reshape(a.shape[0] // 2, 2, a.shape[1] // 2, 2, 4).mean((1, 3))


def strip(a):
    """A tira em pe do meio de um quadro, com margem transparente."""
    w = a.shape[1]
    s = a[:, w * 3 // 8:w * 5 // 8].copy()
    s[:, :5, 3] = 0
    s[:, -5:, 3] = 0
    return s


JOBS = {
    "bloom0": (bloom, 5), "bloom1": (bloom, 29), "fine0": (spray, 71, 0.058, 0.0150, 0.3, 0.1, 2), "fine1": (spray, 83, 0.058, 0.0150, 0.3, 0.1, 2, 0.3),
    "palm0": (palmate, 7), "palm1": (palmate, 41), "weep0": (strands, 3), "weep1": (strands, 17),
    "coco0": (frond, 11, 62, 0.112, 0.0125, 0.03, 0.18), "coco1": (frond, 23, 54, 0.108, 0.0125, 0.16, 0.26),
    "jucara": (frond, 31, 72, 0.105, 0.0075, 0.03, 0.34, 0.14), "fern": (fern, 9),
    "fan": (fan, 13), "bamboo": (spray, 19, 0.150, 0.0170, 0.0, 0.15, 0, 0.45),
    "banana0": (banana, 5, 3), "banana1": (banana, 27, 13),
}


def run(key):
    f, *args = JOBS[key]
    return f(*args)


if __name__ == "__main__":
    if len(sys.argv) > 1:
        pintar_texturas.OUT = sys.argv[1]
    from concurrent.futures import ProcessPoolExecutor
    with ProcessPoolExecutor(6) as pool:
        r = dict(zip(JOBS, pool.map(run, JOBS)))
    for k in r:
        print(k, "cobertura", round(float((r[k][..., 3] > 0.42).mean()), 2))
    low = np.concatenate([r["bloom0"], r["bloom1"], r["fine0"], r["fine1"]], 1)
    high = np.concatenate([r["palm0"], r["palm1"], r["weep0"], r["weep1"]], 1)
    save(np.concatenate([low, high], 0), "copas_b.png")
    square = np.concatenate([half(r["bamboo"]), half(r["fan"])], 0)
    save(np.concatenate([strip(r["coco0"]), strip(r["coco1"]), strip(r["jucara"]), strip(r["fern"]), square,
                         strip(r["banana0"]), strip(r["banana1"])], 1), "palmas.png")
