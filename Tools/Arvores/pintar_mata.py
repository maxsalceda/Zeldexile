"""Pinta as folhas do sub-bosque da Mata da Jucara (python pintar_mata.py [pasta de saida]).

mata.png  2048x2048. Metade de baixo, oito tiras em pe de 256x1024: samambaia, cipo folhudo, cipo ralo, barba-de-velho,
          lamina de bromelia, folha inteira de heliconia, fronde larga da guaricanga e o cacho de bracteas da heliconia.
          Metade de cima, oito quadros de 512: (fila de baixo) taioba, taioba nova, guaimbe, imbe; (fila de cima)
          manto de folhas, manto de samambaia, folhico, folhico ralo.
Sao dados, nao cor, como em pintar_texturas.py: R = tom, G = luz fina, B = sorteio por folha, A = recorte.
Tudo cresce de baixo (onde prende) para cima (a ponta solta); os mantos ficam de pe, com as folhas para baixo.
"""
import sys
import numpy as np
from pintar_texturas import Canvas, N, smooth, save
import pintar_texturas
from pintar_flora import frond, half, strip


def vine(seed, leaves, size, wander):
    """Um cipo que pende: talo fino que serpenteia e folhas em coracao alternadas, menores na ponta."""
    rng = np.random.default_rng(seed)
    c = Canvas()
    phase = rng.uniform(0, 6.28)

    def spine(t):
        return np.array([N * (0.5 + wander * np.sin(phase + t * 9.0) * (0.4 + t)), N * (0.012 + 0.95 * t)])
    for i in range(70):
        c.twig(spine(i / 70), spine((i + 1) / 70), 7 - 4 * i / 70, 7 - 4 * (i + 1) / 70, 0.17)
    items = []
    for i in range(leaves):
        t = (i + rng.uniform(0.1, 0.9)) / leaves
        side = 1 if i % 2 else -1
        items.append((rng.uniform(), t, side))
    for d, t, side in sorted(items):
        p = spine(t)
        ang = np.pi / 2 + side * rng.uniform(0.35, 1.15)
        s = N * size * (1.05 - 0.5 * t) * rng.uniform(0.75, 1.15)
        hub = p + s * 0.22 * np.array([np.cos(ang), np.sin(ang)])
        c.twig(p, hub, 2.6, 2.0, 0.2)
        c.shade(hub, s * 0.7, 0.18)
        c.leaf(hub, ang, s, s * 0.36, 0.34 + 0.12 * d + rng.uniform(-0.03, 0.05), rng.uniform(), side * -0.14, 0.75, 5, 0.4)
    return c.done()


def beard(seed):
    """Barba-de-velho: fios finos e emaranhados que caem juntos e se separam na ponta."""
    rng = np.random.default_rng(seed)
    c = Canvas()
    for k in range(46):
        x = N * (0.5 + rng.normal(0, 0.036))
        p = np.array([x, N * 0.012])
        length = N * rng.uniform(0.35, 0.95)
        steps = 34
        a, w = rng.uniform(0, 6.28), rng.uniform(3, 9)
        drift = (x / N - 0.5) * rng.uniform(0.2, 1.2)
        tone = 0.30 + 0.26 * (k / 46) + rng.uniform(-0.04, 0.04)
        rnd = rng.uniform()
        for i in range(steps):
            t = i / steps
            q = p + length / steps * np.array([0.30 * np.sin(a + t * w * 2) + drift, 1.0])
            width = 6.5 * (1 - 0.7 * t)
            c.twig(p, q, width, width * 0.95, tone + 0.10 * t)
            if rng.uniform() < 0.55:
                g = np.pi / 2 + rng.choice((-1, 1)) * rng.uniform(0.4, 1.0)
                c.leaf(q, g, N * 0.026, N * 0.0032, tone + 0.12, rnd, rng.uniform(-0.4, 0.4), 0, 0, 0.1)
            p = q
    d = c.d
    d[..., 2] = np.where(d[..., 3] > 0, 0.5, d[..., 2])
    return c.done()


def blade(seed):
    """Lamina de bromelia: fita que afina na ponta, com faixas claras atravessadas e serrilha curta."""
    rng = np.random.default_rng(seed)
    c = Canvas()
    yy, xx = np.mgrid[0:N, 0:N].astype(np.float32)
    t = np.clip((yy - N * 0.012) / (N * 0.972), 0, 1)
    half_ = N * 0.098 * (0.80 + 0.35 * t) * np.sqrt(np.clip(1 - t ** 4.2, 0, 1)) * (0.72 + 0.28 * smooth(0, 0.08, t))
    half_ += N * 0.0035 * (np.abs((yy / (N * 0.017)) % 1 - 0.5) * 2 - 0.5)
    s = (xx - N * 0.5)
    cover = smooth(half_ + 1.5, half_ - 1.5, np.abs(s)) * (yy > N * 0.012) * (yy < N * 0.984)
    e = np.abs(s) / np.maximum(half_, 1)
    band = np.sin(yy / N * 74 + 2.2 * np.sin(yy / N * 9) + 1.3 * e) * 0.5 + 0.5
    band = smooth(0.62, 0.9, band) * (1 - 0.5 * e)
    r = 0.40 - 0.13 * (1 - e) ** 2 + 0.11 * t + 0.10 * band + np.where(s > 0, 0.05, -0.03)
    g = 0.30 * smooth(0.74, 0.94, e) + 0.20 * band
    for i, v in enumerate((r, g, np.full_like(r, 0.5))):
        c.d[..., i] = np.where(cover > 0, v, c.d[..., i])
    c.d[..., 3] = cover
    return c.done()


def paddle(seed):
    """Folha inteira de heliconia: mais estreita que a da bananeira, nervuras finas e a ponta em gota."""
    c = Canvas()
    root = np.array([N * 0.5, N * 0.012])
    c.twig(root, root + np.array([0, N * 0.2]), 13, 9, 0.28)
    c.leaf(root + np.array([0, N * 0.17]), np.pi / 2, N * 0.80, N * 0.108, 0.42, 0.5, 0.02, 0.45, 38, 0.55)
    d = c.d
    xx = np.mgrid[0:N, 0:N][1].astype(np.float32)
    yy = np.mgrid[0:N, 0:N][0].astype(np.float32)
    mid = np.exp(-((xx - N * 0.5) / (N * 0.006)) ** 2)
    d[..., 1] = np.clip(d[..., 1] + 0.7 * mid * d[..., 3], 0, 1)
    d[..., 0] += 0.05 * np.sign(xx - N * 0.5) * d[..., 3]
    d[..., 2] = np.where(d[..., 3] > 0, 0.35 + 0.3 * (xx > N * 0.5) + 0.1 * np.sin(yy / N * 40), d[..., 2])
    return c.done()


def bracts(seed):
    """Cacho da heliconia: a haste faz ziguezague e de cada curva sai uma bractea em forma de barco."""
    rng = np.random.default_rng(seed)
    c = Canvas()
    count = 8
    y = lambda t: N * (0.30 + 0.62 * t)
    x = lambda i: N * (0.5 + (0.012 if i % 2 else -0.012))
    c.twig(np.array([N * 0.5, N * 0.012]), np.array([x(0), y(0)]), 12, 11, 0.30)
    for i in range(count):
        t, u = i / count, (i + 1) / count
        c.twig(np.array([x(i), y(t)]), np.array([x(i + 1), y(u)]), 13 * (1 - 0.6 * t), 13 * (1 - 0.6 * u), 0.42)
    for i in range(count)[::-1]:
        t = i / count
        side = 1 if i % 2 else -1
        length = N * (0.120 - 0.055 * t)
        ang = np.pi / 2 - side * (1.02 - 0.42 * t)
        at = np.array([x(i), y(t)])
        c.shade(at, length * 0.6, 0.22)
        c.leaf(at, ang, length * 1.06, length * 0.21, 0.46 + 0.04 * t, 0.2 + 0.6 * rng.uniform(), side * 0.16, 0.35, 0, 0.5)
        # A borda de cima clareia: e ali que a bractea se abre.
        c.leaf(at + np.array([0, length * 0.05]), ang + side * -0.10, length * 0.95, length * 0.055, 0.66, 0.9, side * 0.16, 0.2, 0, 0.5)
    c.leaf(np.array([x(count), y(1.0) - N * 0.02]), np.pi / 2, N * 0.07, N * 0.013, 0.48, 0.4, 0, 0.3, 0, 0.5)
    return c.done()


def heart(seed, lobes, wide, veins, wave):
    """Folha grande em coracao (taioba, imbe): cabo ate o encaixe, dois lobos para tras, nervuras claras."""
    rng = np.random.default_rng(seed)
    c = Canvas()
    yy, xx = np.mgrid[0:N, 0:N].astype(np.float32)
    joint, top, low = N * (0.14 + lobes), N * 0.975, N * 0.10
    s = (xx - N * 0.5) / N
    y = (yy - joint) / (top - joint)          # 0 no encaixe, 1 na ponta
    down = (joint - yy) / max(joint - low, 1)  # 0 no encaixe, 1 no fim dos lobos
    up = np.clip(y, 0, 1)
    # Largura para cima: cheia perto do encaixe, ponta em gota. Para baixo: cada lobo e uma meia-lua afastada do meio.
    half_ = wide * np.sqrt(np.clip(1 - up ** 1.75, 0, 1)) * (1 - 0.34 * up) + 0.010 * wave * np.sin(up * 23 + np.sign(s) * 0.8) * smooth(0, 0.12, up)
    dn = np.clip(down, 0, 1)
    lobe_mid, lobe_half = wide * 0.5 * (1 + 0.16 * dn), wide * 0.5 * np.sqrt(np.clip(1 - dn ** 2.4, 0, 1))
    outer, inner = lobe_mid + lobe_half, lobe_mid - lobe_half + 0.006
    a = np.abs(s)
    px = 1.5 / N
    above = smooth(half_ + px, half_ - px, a) * (y >= 0) * (y <= 1)
    below = smooth(outer + px, outer - px, a) * smooth(inner - px, inner + px, a) * (down > 0) * (down < 1)
    cover = np.maximum(above, below)
    side = np.where(s > 0, 1.0, -1.0)
    edge = np.where(y >= 0, a / np.maximum(half_, 1e-3), a / np.maximum(outer, 1e-3))
    r = 0.385 + side * 0.055 + 0.10 * up + 0.05 * np.sin(up * 23 + side) * wave * edge
    g = np.zeros_like(r)
    # Nervura central, uma para cada lobo e as laterais, em arco para a ponta.
    def rib(dist, w):
        return 1 - smooth(w * 0.4, w, np.abs(dist))
    g = np.maximum(g, 0.75 * rib(s, 0.0085 * (1.15 - 0.8 * up)) * (y > -0.02))
    lobe = (a - wide * 0.36 * dn ** 0.9 - wide * 0.24 * dn)
    g = np.maximum(g, 0.6 * rib(lobe, 0.0065) * (down > 0) * (down < 0.8))
    k = ((yy / N - joint / N) - a * 0.62 + a * a * 0.5) / ((top - joint) / N) * veins
    line = np.abs((k + 0.5) % 1 - 0.5) / veins * ((top - joint) / N)
    fade = smooth(0.02, 0.10, edge) * (1 - smooth(0.80, 0.97, edge))
    g = np.maximum(g, 0.46 * (1 - smooth(0.0012, 0.0042, line)) * fade * (k > -veins * 0.45))
    # Entre as nervuras o limbo estufa: cada gomo tem um lado claro.
    puff = ((k + 0.5) % 1 - 0.5)
    r += 0.055 * puff * fade - 0.04 * (1 - smooth(0.0, 0.03, line)) * fade
    g = np.maximum(g, 0.22 * smooth(0.86, 0.97, edge) * (side > 0))
    g += 0.20 * np.exp(-((edge - 0.42) / 0.22) ** 2) * (side > 0) * smooth(0.0, 0.3, y) * (1 - smooth(0.5, 0.85, y))
    rnd = 0.5 + 0.22 * side + 0.08 * np.floor(k) % 1 * 0
    for i, v in enumerate((r, np.clip(g, 0, 1), rnd)):
        c.d[..., i] = c.d[..., i] * (1 - cover) + v * cover
    c.d[..., 3] = np.maximum(c.d[..., 3], cover)
    # Alguns furos de lagarta e rasgos na beirada: folha de mata nenhuma e inteira.
    for _ in range(3):
        t = rng.uniform(0.25, 0.8)
        q = np.array([N * (0.5 + rng.choice((-1, 1)) * wide * rng.uniform(0.35, 0.8) * (1 - 0.5 * t)), joint + (top - joint) * t])
        rad = N * rng.uniform(0.007, 0.014)
        hole = np.hypot((xx - q[0]) * 1.5, yy - q[1]) < rad * (1 + 0.3 * np.sin(np.arctan2(yy - q[1], xx - q[0]) * 3))
        c.d[..., 3] = np.where(hole, 0, c.d[..., 3])
    return c.done()


def lobed(seed):
    """Guaimbe: folha recortada ate perto da nervura, dedos largos e ondulados, um cabo comprido."""
    rng = np.random.default_rng(seed)
    c = Canvas()
    base = np.array([N * 0.5, N * 0.27])
    fingers = 9
    items = []
    for i in range(fingers):
        t = i / (fingers - 1)
        at = base + np.array([0, N * 0.50 * t])
        for side in (-1, 1):
            ang = np.pi / 2 - side * (2.15 - 1.72 * t ** 0.85 + rng.uniform(-0.05, 0.05))
            length = N * (0.33 - 0.03 * abs(t - 0.35) * 4 - 0.13 * t ** 2) * rng.uniform(0.93, 1.05)
            items.append((rng.uniform(), at, ang, length, side, t))
    # O miolo inteiro, por baixo dos dedos.
    c.leaf(base - np.array([0, N * 0.03]), np.pi / 2, N * 0.62, N * 0.105, 0.35, 0.5, 0, 0.6, 0, 0.2)
    for d, at, ang, length, side, t in sorted(items, key=lambda e: e[0]):
        tone = 0.36 + 0.09 * d + (0.05 if side > 0 else -0.02)
        c.leaf(at, ang, length, N * 0.036 * (1.1 - 0.3 * t), tone, 0.35 + 0.3 * rng.uniform(), side * rng.uniform(0.08, 0.2), 0.8, 9, 0.45)
    c.leaf(base + np.array([0, N * 0.46]), np.pi / 2, N * 0.235, N * 0.05, 0.42, 0.5, 0, 0.6, 7, 0.4)
    yy, xx = np.mgrid[0:N, 0:N].astype(np.float32)
    mid = np.exp(-((xx - N * 0.5) / (N * 0.0055)) ** 2) * (yy > base[1]) * (yy < N * 0.9)
    c.d[..., 1] = np.clip(c.d[..., 1] + 0.7 * mid * c.d[..., 3], 0, 1)
    return c.done()


def mantle(seed, count, size, wide, veins):
    """Cortina de folhas sobrepostas que veste uma parede ou um tronco: pontas para baixo, contorno vazado."""
    rng = np.random.default_rng(seed)
    c = Canvas()
    middle = np.array([N * 0.5, N * 0.53])
    spots = []
    while len(spots) < count:
        p = np.array([N * rng.uniform(0.08, 0.92), N * rng.uniform(0.14, 0.95)])
        d = (p - middle) / (N * np.array([0.42, 0.42]))
        a = np.arctan2(d[1], d[0])
        rim = 0.86 + 0.16 * np.sin(a * 3 + seed) + 0.10 * np.sin(a * 7 + seed * 2)
        if np.hypot(*d) > rim * np.sqrt(rng.uniform(0.75, 1.0)):
            continue
        spots.append((p[1] * -0.6 / N + rng.uniform(0, 0.55), p, np.hypot(*d)))
    # Ramos por baixo, para as folhas soltas da beira nao flutuarem.
    for k in range(9):
        a = rng.uniform(0, 6.28)
        q = middle + N * 0.36 * np.array([np.cos(a), np.sin(a)])
        c.twig(middle, q, 7, 3, 0.18)
    ranks = sorted(spots, key=lambda e: e[0])
    for i, (d, p, away) in enumerate(ranks):
        near = i / len(ranks)
        ang = -np.pi / 2 + (p[0] / N - 0.5) * 1.5 + rng.uniform(-0.5, 0.5)
        s = N * size * rng.uniform(0.7, 1.2) * (1 - 0.25 * away)
        v = np.array([np.cos(ang), np.sin(ang)])
        c.shade(p + v * s * 0.5 - np.array([0, s * 0.2]), s * 0.72, 0.30)
        c.leaf(p - v * s * 0.3, ang, s, s * wide, 0.28 + 0.20 * near + rng.uniform(-0.05, 0.05), rng.uniform(), rng.uniform(-0.14, 0.14), 0.75 if wide > 0.2 else 0.2, veins, 0.42)
    return c.done()


def ferny(seed):
    """Tufo de samambaia pendente: frondes que saem do alto e caem em arco para os lados."""
    rng = np.random.default_rng(seed)
    c = Canvas()
    root = np.array([N * 0.5, N * 0.80])
    arms = []
    for k in range(17):
        f = k / 16 * 2 - 1
        if k == 8:
            continue
        arms.append((rng.uniform() + (0.5 if k % 2 else 0), (k % 2, f)))
    for d, (low, f) in sorted(arms):
        p = root + np.array([f * N * 0.05, rng.uniform(-0.02, 0.03) * N])
        # As de tras sobem e caem para os lados; as da frente ja nascem pendentes e fecham o meio.
        g = np.pi / 2 - f * 1.9 - 0.25 * np.sign(f) if not low else -np.pi / 2 + f * 1.25
        length = N * (rng.uniform(0.50, 0.64) if not low else rng.uniform(0.48, 0.70) * (1 - 0.2 * abs(f)))
        d = min(1.0, d * 0.7)
        n = 30
        side0 = np.sign(f) if abs(f) > 0.05 else rng.choice((-1, 1))
        pts = []
        for i in range(n):
            t = i / n
            # Cada fronde cai para o seu lado ate apontar para baixo.
            goal = -np.pi / 2 if side0 > 0 else np.pi * 1.5
            if low:
                goal = -np.pi / 2 - f * 0.12
            g += np.clip(goal - g, -0.13, 0.13) * (1.0 if t < 0.6 else 0.35)
            q = p + length / n * np.array([np.cos(g), np.sin(g)])
            pts.append((p, q, g, t))
            p = q
        for p, q, g, t in pts:
            c.twig(p, q, 5 - 3.5 * t, 5 - 3.5 * t, 0.22)
        tone = 0.30 + 0.17 * d
        for p, q, g, t in pts:
            size = N * 0.052 * np.sin(np.pi * min(1, t * 0.92 + 0.10)) ** 0.7
            for side in (-1, 1):
                for h in (0.0, 0.5):
                    c.leaf(p + (q - p) * h, g + side * (1.15 - 0.4 * t), size * rng.uniform(0.85, 1.1), size * 0.17, tone + 0.10 * t + (0.04 if side > 0 else -0.02), rng.uniform(), 0, 0.3, 0, 0.25)
    d = c.d
    low = d[: int(N * 0.02)]
    low[..., 3] = 0
    return c.done()


def litter(seed, count, reach):
    """Folhico: folhas secas de varios tamanhos, umas sobre as outras, mais ralas na beirada."""
    rng = np.random.default_rng(seed)
    c = Canvas()
    middle = np.array([N * 0.5, N * 0.5])
    for k in range(9):
        a, b = rng.uniform(0, 6.28), rng.uniform(-0.6, 0.6)
        p = middle + N * rng.uniform(0, reach * 0.7) * np.array([np.cos(a), np.sin(a)])
        q = p + N * rng.uniform(0.10, 0.24) * np.array([np.cos(a + b + 1.5), np.sin(a + b + 1.5)])
        c.twig(p, q, 7, 3, 0.20)
    for i in range(count):
        k = i / count
        a = rng.uniform(0, 6.28)
        r = N * reach * np.sqrt(rng.uniform()) * (0.80 + 0.22 * np.sin(a * 3 + seed) + 0.12 * np.sin(a * 5 + 2 * seed))
        p = middle + r * np.array([np.cos(a), np.sin(a)])
        ang = rng.uniform(0, 6.28)
        s = N * rng.uniform(0.055, 0.115)
        kind = rng.uniform()
        w = 0.20 if kind < 0.4 else 0.30 if kind < 0.8 else 0.12
        v = np.array([np.cos(ang), np.sin(ang)])
        c.shade(p + v * s * 0.5 - np.array([s * 0.06, s * 0.10]), s * 0.62, 0.30)
        c.leaf(p, ang, s, s * w, 0.22 + 0.22 * k + rng.uniform(-0.08, 0.14), rng.uniform(), rng.uniform(-0.3, 0.3), 0.4, 6, 0.22)
    return c.done()


JOBS = {
    "fern": (frond, 51, 44, 0.104, 0.0135, 0.02, 0.10, 0.07), "vine0": (vine, 3, 30, 0.085, 0.012), "vine1": (vine, 14, 20, 0.062, 0.022),
    "beard": (beard, 8), "blade": (blade, 2), "paddle": (paddle, 4), "wide": (frond, 77, 17, 0.112, 0.024, 0.0, 0.14, 0.24), "bracts": (bracts, 6),
    "taioba": (heart, 5, 0.22, 0.335, 7, 1.0), "nova": (heart, 21, 0.17, 0.25, 6, 0.5), "guaimbe": (lobed, 12), "imbe": (heart, 33, 0.14, 0.205, 8, 0.7),
    "manto": (mantle, 9, 120, 0.150, 0.34, 5), "renda": (ferny, 5), "folhico": (litter, 4, 270, 0.44), "ralo": (litter, 31, 95, 0.42),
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
    strips = np.concatenate([strip(r[k]) for k in ("fern", "vine0", "vine1", "beard", "blade", "paddle", "wide", "bracts")], 1)
    row0 = np.concatenate([half(r[k]) for k in ("taioba", "nova", "guaimbe", "imbe")], 1)
    row1 = np.concatenate([half(r[k]) for k in ("manto", "renda", "folhico", "ralo")], 1)
    save(np.concatenate([strips, row0, row1], 0), "mata.png")
