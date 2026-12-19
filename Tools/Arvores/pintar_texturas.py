"""Pinta as texturas das arvores do Vale Inicial (python pintar_texturas.py [araucaria]).

copas.png  4096x2048, quatro colunas por duas linhas, dois ramos por especie. Linha de baixo: frondosa, frondosa,
           laranjeira, laranjeira. Linha de cima: pereira, pereira, conifera, conifera.
miolo.png  1024, folhas em camadas sem recorte, repete nos dois eixos.
araucaria.png  2048x1024, dois tufos da Arvore Ancia: cordas de folhas duras em espiral, abertas em leque.
casca.png  512x1024, casca em placas, repete nos dois eixos.
Sao dados, nao cor: R = tom (0,5 neutro), G = luz fina de nervuras e quinas, B = sorteio por folha/placa,
A = recorte (so nas copas). A cor vem dos vertices e do shader, entao a mesma folha serve a toda especie.
"""
import os
import numpy as np
from PIL import Image

OUT = os.path.join(os.path.dirname(__file__), "..", "..", "Zeldexile", "Assets", "Zeldexile", "Resources", "Textures")
N = 2048  # cada tufo e pintado no dobro e reduzido


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


class Canvas:
    def __init__(self):
        self.d = np.zeros((N, N, 4), np.float32)
        self.d[..., :3] = (0.34, 0.0, 0.5)

    def window(self, pts, pad):
        p = np.asarray(pts)
        x0, y0 = np.maximum(np.floor(p.min(0) - pad).astype(int), 0)
        x1, y1 = np.minimum(np.ceil(p.max(0) + pad).astype(int), N)
        if x1 <= x0 or y1 <= y0:
            return None
        yy, xx = np.mgrid[y0:y1, x0:x1].astype(np.float32)
        return slice(y0, y1), slice(x0, x1), xx, yy

    def shade(self, at, radius, amount):
        """Sombra suave que uma folha deixa nas de baixo."""
        w = self.window([at], radius)
        if w is None:
            return
        ys, xs, xx, yy = w
        k = 1 - smooth(0.2, 1, np.hypot(xx - at[0], yy - at[1]) / radius)
        self.d[ys, xs, 0] *= 1 - amount * k

    def leaf(self, root, angle, length, width, tone, rnd, curve=0.0, blunt=0.0, veins=6, gloss=0.3):
        """Folha com nervura, uma metade mais clara (dobra) e ponta que pega luz. y cresce para cima."""
        ca, sa = np.cos(angle), np.sin(angle)
        tip = (root[0] + ca * length, root[1] + sa * length)
        w = self.window([root, tip], width * 1.4 + abs(curve) * length)
        if w is None:
            return
        ys, xs, xx, yy = w
        dx, dy = xx - root[0], yy - root[1]
        t = (dx * ca + dy * sa) / length
        s = (-dx * sa + dy * ca) - curve * length * t * t
        tt = np.clip(t, 0, 1)
        half = width * (np.sin(np.pi * tt ** (0.72 + blunt * 0.3)) ** (0.85 - blunt * 0.25)) * (1 - 0.22 * tt * (1 - blunt)) + 1e-3
        edge = np.abs(s) / half
        px = 1.5
        cover = smooth(half + px, half - px, np.abs(s)) * (t > 0) * (t < 1)
        stem = (np.abs(s) < length * 0.016) * (t > -0.18) * (t <= 0.05)
        cover = np.maximum(cover, stem)
        fold = np.where(s * np.sign(ca + 1e-6) > 0, 0.085, -0.075)
        vein = 1 - smooth(0.0, 0.085, np.abs(s) / width)
        side = np.abs(((t - edge * 0.16) * veins) % 1 - 0.5)
        side = (1 - smooth(0.03, 0.13, side)) * smooth(0.12, 0.3, edge) * (1 - smooth(0.75, 0.95, edge))
        rim = smooth(0.72, 0.95, edge) * (1 - smooth(0.98, 1.05, edge))
        r = tone + fold + 0.16 * (tt - 0.45) - 0.05 * side
        g = np.clip(0.55 * vein * (1 - 0.6 * tt) + 0.2 * rim * (s * ca > 0)
                    + gloss * np.exp(-((edge - 0.42) / 0.2) ** 2) * (s * ca > 0) * smooth(0.2, 0.5, tt) * (1 - smooth(0.62, 0.86, tt)), 0, 1)
        d = self.d[ys, xs]
        for c, v in enumerate((r, g, np.full_like(r, rnd))):
            d[..., c] = d[..., c] * (1 - cover) + v * cover
        d[..., 3] = np.maximum(d[..., 3], cover)

    def twig(self, a, b, w0, w1, tone=0.2):
        w = self.window([a, b], w0 + 3)
        if w is None:
            return
        ys, xs, xx, yy = w
        a, b = np.asarray(a, float), np.asarray(b, float)
        ab = b - a
        t = np.clip(((xx - a[0]) * ab[0] + (yy - a[1]) * ab[1]) / (ab @ ab), 0, 1)
        dist = np.hypot(xx - a[0] - t * ab[0], yy - a[1] - t * ab[1])
        half = w0 + (w1 - w0) * t
        k = smooth(half + 1.5, half - 1.5, dist)
        d = self.d[ys, xs]
        d[..., 0] = d[..., 0] * (1 - k) + tone * k
        d[..., 1] *= 1 - k
        d[..., 3] = np.maximum(d[..., 3], k)

    def done(self):
        d = self.d
        # Sob o recorte fica o tom medio do tufo, para os mips nao puxarem halo.
        m = d[..., 3:4]
        mean = (d[..., :3] * m).sum((0, 1)) / m.sum()
        rgb = d[..., :3] * m + mean * (1 - m)
        out = np.concatenate([rgb, m], -1).reshape(N // 2, 2, N // 2, 2, 4).mean((1, 3))
        a = out[..., 3]
        e = 10  # margem transparente entre vizinhos do atlas
        a[:e] = a[-e:] = 0
        a[:, :e] = a[:, -e:] = 0
        return out


def spray(seed, leaf, width, blunt, gloss, veins, droop=0.0):
    """Ramo aberto em leque: sai de baixo, se divide em brotos e cada broto leva folhas miudas alternadas.
    O contorno e irregular e vazado, entao varios ramos cruzados se misturam sem que se veja o cartao."""
    rng = np.random.default_rng(seed)
    c = Canvas()
    L0 = leaf * N
    shoots = []
    root = np.array([N * 0.5, N * 0.03])

    def grow(a, ang, length, bend, level):
        """Segue um broto curvo e devolve seus pontos e direcoes."""
        n = max(3, int(length / (L0 * 0.52)))
        pts, p, g = [], np.array(a, float), ang
        for i in range(n + 1):
            pts.append((p.copy(), g))
            g += bend / n + rng.uniform(-0.05, 0.05)
            p = p + length / n * np.array([np.cos(g), np.sin(g)])
        shoots.append((level, pts))
        return pts

    arms = 5
    for i in range(arms):
        k = i / (arms - 1) * 2 - 1
        k += rng.uniform(-0.12, 0.12)
        arm = grow(root, np.pi / 2 - k * 0.86, N * (0.83 - 0.25 * abs(k)) * rng.uniform(0.88, 1.03), k * 0.22 - droop * np.sign(k), 0)
        for j in range(2, len(arm) - 1, 2):
            p, g = arm[j]
            t = j / len(arm)
            for side in (-1, 1):
                if rng.uniform() < 0.16:
                    continue
                grow(p, g + side * rng.uniform(0.55, 0.95), N * 0.215 * (1.15 - 0.70 * t) * rng.uniform(0.72, 1.2), -side * rng.uniform(0.0, 0.5), 1)

    items = []
    for level, pts in shoots:
        depth = rng.uniform()
        for q, (p, g) in enumerate(pts):
            t = q / (len(pts) - 1)
            if level == 0 and t < 0.30:
                continue
            for side in (-1, 1):
                items.append((depth + 0.35 * t + (0.3 if level else 0) + rng.uniform(-0.1, 0.1), p, g + side * rng.uniform(0.45, 1.15) * (1 - 0.45 * t), t))
        p, g = pts[-1]
        items.append((depth + 0.8, p, g, 1.0))
    for level, pts in shoots:
        for (p, _), (q, _) in zip(pts, pts[1:]):
            c.twig(p, q, 7 - 4 * level, 5 - 3 * level)
    low, high = 0.0, 1.95
    for d, p, ang, t in sorted(items, key=lambda e: e[0]):
        size = L0 * rng.uniform(0.74, 1.16)
        near = np.clip((d - low) / (high - low), 0, 1)
        out = np.clip(np.hypot(*(p - root)) / (N * 0.95), 0, 1)
        # As de tras ficam na sombra das da frente; as pontas do ramo pegam luz.
        tone = 0.30 + 0.17 * near + 0.11 * out + 0.045 * np.sin(ang) + rng.uniform(-0.075, 0.075)
        v = np.array([np.cos(ang), np.sin(ang)])
        c.shade(p + v * size * 0.45 - np.array([0, size * 0.16]), size * 0.62, 0.24)
        c.leaf(p, ang, size, width * N * rng.uniform(0.82, 1.18), tone, rng.uniform(), rng.uniform(-0.18, 0.18), blunt, veins, gloss)
    return c.done()


def carpet(seed, leaf, width, blunt, count):
    """Folhas miudas em camadas, sem recorte, repetindo nos dois eixos: veste o miolo da copa."""
    rng = np.random.default_rng(seed)
    c = Canvas()
    c.d[..., 0] = 0.20
    for i in range(count):
        k = i / count
        p = rng.uniform(0, N, 2)
        ang = rng.uniform(0, 2 * np.pi)
        size = leaf * N * rng.uniform(0.75, 1.2)
        tone = 0.24 + 0.27 * k + 0.05 * np.sin(ang) + rng.uniform(-0.07, 0.07)
        w, r, bend = width * N * rng.uniform(0.85, 1.15), rng.uniform(), rng.uniform(-0.16, 0.16)
        for ox in (-N, 0, N):
            for oy in (-N, 0, N):
                q = p + (ox, oy)
                if q.min() < -size * 1.6 or q.max() > N + size * 1.6:
                    continue
                c.shade(q + size * 0.45 * np.array([np.cos(ang), np.sin(ang)]) - np.array([0, size * 0.14]), size * 0.7, 0.26)
                c.leaf(q, ang, size, w, tone, r, bend, blunt, 4, 0.2)
    return c.d[..., :3].reshape(N // 2, 2, N // 2, 2, 3).mean((1, 3))


def bough(seed):
    """Galho de conifera deitado: eixo de baixo para cima, raminhos alternados e vazados com agulhas finas."""
    rng = np.random.default_rng(seed)
    c = Canvas()
    x, base, top = N / 2, N * 0.02, N * 0.95

    def needles(a, b, size, tone):
        a, b = np.asarray(a, float), np.asarray(b, float)
        L = np.hypot(*(b - a))
        ang = np.arctan2(*(b - a)[::-1])
        n = max(5, int(L / (N * 0.0085)))
        for i in range(n):
            t = i / (n - 1)
            p = a + (b - a) * t
            for s in (-1, 1):
                la = ang + s * (0.85 - 0.45 * t) + rng.uniform(-0.16, 0.16)
                c.leaf(p, la, size * (1 - 0.35 * t) * rng.uniform(0.75, 1.2), size * 0.095, tone + 0.15 * t + rng.uniform(-0.08, 0.08),
                       rng.uniform(), s * 0.08, 0.3, 1, 0.0)
        c.leaf(b, ang, size * 0.8, size * 0.12, tone + 0.2, rng.uniform(), 0, 0.3, 1, 0.0)

    rows = 15
    c.twig((x, 0), (x, top), 13, 4, 0.16)
    for i in range(rows):
        t = i / rows
        for s in (-1, 1):
            y = base + (top - base) * (0.02 + 0.87 * t) + rng.uniform(-18, 18) + s * N * 0.012
            spread = N * 0.46 * (np.sin(np.pi * (0.15 + 0.81 * t) ** 0.80)) * rng.uniform(0.72, 1.08)
            end = np.array([x + s * spread * 0.88, y + spread * rng.uniform(0.38, 0.62)])
            start = np.array([x, y])
            c.shade((start + end) / 2, spread * 0.45, 0.2)
            c.twig(start, end, 6, 2, 0.2)
            # Cada ramo se divide: dois raminhos curtos por lado.
            for q in (0.36, 0.62):
                at = start + (end - start) * q
                d = (end - start) * (0.40 - 0.16 * q)
                for turn in (-0.62, 0.62):
                    v = np.array([d[0] * np.cos(turn) - d[1] * np.sin(turn), d[0] * np.sin(turn) + d[1] * np.cos(turn)])
                    needles(at, at + v, N * 0.036, 0.33 + 0.07 * t)
            needles(start, end, N * 0.042, 0.40 + 0.08 * t)
    needles((x, N * 0.4), (x, top - N * 0.02), N * 0.05, 0.47)
    return c.done()


def ropes(seed, arms=11):
    """Tufo de araucaria: cordas que sobem em leque, vestidas de folhas curtas, duras e pontudas em espiral."""
    rng = np.random.default_rng(seed)
    c = Canvas()
    root = np.array([N * 0.5, N * 0.02])
    cords = []
    for i in range(arms):
        k = (i + 0.5) / arms * 2 - 1 + rng.uniform(-0.07, 0.07)
        cords.append((rng.uniform() + 0.6 * (1 - abs(k)), k, N * (0.90 - 0.26 * k * k) * rng.uniform(0.80, 1.03)))
    cords.sort()
    for order, (_, k, length) in enumerate(cords):
        depth = order / (arms - 1)
        a, p, pts = np.pi / 2 - k * 1.12, root.copy(), []
        steps = int(length / (N * 0.0155))
        for q in range(steps + 1):
            t = q / steps
            pts.append((p.copy(), a, t))
            # As de fora abrem e depois se erguem, como candelabros.
            a += (k * 0.95 * (t - 0.12) + rng.uniform(-0.12, 0.12)) / steps * 1.5
            p = p + length / steps * np.array([np.cos(a), np.sin(a)])
        for q in range(0, steps, 5):
            c.shade(pts[q][0] + np.array([N * 0.012, -N * 0.016]), N * 0.085, 0.34)
        for (p0, _, _), (p1, _, _) in zip(pts, pts[1:]):
            c.twig(p0, p1, 13, 12, 0.17)
        for p, a, t in pts:
            if t < 0.10:
                continue
            size = N * 0.066 * (1.0 - 0.28 * t) * (0.6 + 0.4 * smooth(0.1, 0.3, t))
            tone = 0.22 + 0.15 * depth + 0.20 * t
            for turn, scale, lift in ((-0.92, 1.0, -0.03), (0.92, 1.0, 0.0), (-0.42, 0.95, 0.05), (0.42, 0.95, 0.07), (0.0, 0.72, 0.12)):
                g = a + turn * rng.uniform(0.8, 1.2)
                c.leaf(p, g, size * scale * rng.uniform(0.85, 1.15), size * 0.15, tone + lift + 0.04 * np.sin(g) + rng.uniform(-0.05, 0.05),
                       rng.uniform(), -turn * 0.16, 0.0, 1, 0.5)
        tip, a, _ = pts[-1]
        for turn in (-0.8, 0.8, -0.4, 0.4, 0.0):
            c.leaf(tip, a + turn, N * 0.046, N * 0.0085, 0.60 + 0.15 * depth, rng.uniform(), 0, 0.0, 1, 0.5)
    return c.done()


def bark(w=512, h=1024, seed=5):
    """Placas longas e irregulares: fissura escura, quina de cima clara, pinceladas ao comprido. Repete sem emenda."""
    rng = np.random.default_rng(seed)
    cols, rows = 7, 4
    pts = [((i + 0.5 * (j % 2) + rng.uniform(0.12, 0.88)) / cols % 1, (j + rng.uniform(0.1, 0.9)) / rows % 1, rng.uniform())
           for j in range(rows) for i in range(cols)]
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    u, v = xx / w, yy / h

    def wave(fu, fv, p):
        return np.sin(2 * np.pi * (fu * u + fv * v) + p)

    u2 = u + 0.020 * wave(0, 2, 0.4) + 0.016 * wave(1, 4, 2.0) + 0.006 * wave(3, 9, 1.1)
    v2 = v + 0.020 * wave(3, 1, 1.7) + 0.010 * wave(7, 2, 0.2)
    f1 = np.full((h, w), 9.0)
    f2 = f1.copy()
    cell = np.zeros((h, w))
    oy = np.zeros((h, w))
    for px, py, r in pts:
        dx = (u2 - px + 0.5) % 1 - 0.5
        dy = (v2 - py + 0.5) % 1 - 0.5
        d = np.hypot(dx * 1.0, dy * 0.27)
        near = d < f1
        f2 = np.where(near, f1, np.minimum(f2, d))
        cell = np.where(near, r, cell)
        oy = np.where(near, dy, oy)
        f1 = np.where(near, d, f1)
    gap = f2 - f1
    stroke = 0.5 + 0.22 * wave(23, 2, cell * 9) * wave(5, 3, 1) + 0.18 * wave(41, 3, cell * 17) + 0.1 * wave(11, 7, 3)
    # A fissura abre e fecha ao longo do tronco: em muitos trechos as placas se soldam.
    open_ = smooth(-0.55, 0.75, wave(2, 3, 0.9) * 0.6 + wave(5, 2, 2.4) * 0.5 + wave(1, 7, 4.0) * 0.35)
    crack = (1 - smooth(0.0, 0.010 + 0.020 * open_, gap)) * (0.25 + 0.75 * open_)
    hollow = 1 - smooth(0.0, 0.075, gap)
    lip = smooth(0.014, 0.03, gap) * (1 - smooth(0.034, 0.075, gap)) * (0.35 + 0.65 * open_)
    tone = 0.50 + 0.17 * (cell - 0.5) + 0.12 * (stroke - 0.5) + 0.10 * np.clip(oy * 4, -1, 1)
    tone = tone * (1 - 0.56 * crack) * (1 - 0.16 * hollow)
    light = np.clip(lip * (0.45 + 0.55 * smooth(-0.05, 0.12, oy)) * 0.8 + 0.25 * smooth(0.72, 0.9, stroke) * (1 - crack), 0, 1)
    return np.stack([tone, light, cell], -1)


def save(a, name):
    os.makedirs(OUT, exist_ok=True)
    # As linhas crescem para cima, como as UVs.
    Image.fromarray((np.clip(a[::-1], 0, 1) * 255 + 0.5).astype(np.uint8)).save(os.path.join(OUT, name), optimize=True)


JOBS = {
    "broad0": (spray, 3, 0.072, 0.0190, 0.15, 0.22, 4), "broad1": (spray, 31, 0.072, 0.0190, 0.15, 0.22, 4, 0.25),
    "citrus0": (spray, 11, 0.088, 0.0205, 0.0, 0.75, 6), "citrus1": (spray, 43, 0.088, 0.0205, 0.0, 0.75, 6, 0.25),
    "pear0": (spray, 23, 0.078, 0.0255, 0.45, 0.35, 4), "pear1": (spray, 57, 0.078, 0.0255, 0.45, 0.35, 4, 0.25),
    "pine0": (bough, 7), "pine1": (bough, 19), "carpet": (carpet, 5, 0.085, 0.0235, 0.15, 1500), "bark": (bark,),
}


def run(key):
    f, *args = JOBS[key]
    return f(*args)


if __name__ == "__main__":
    import sys
    if "araucaria" in sys.argv:
        save(np.concatenate([ropes(3), ropes(17)], 1), "araucaria.png")
        sys.exit()
    from concurrent.futures import ProcessPoolExecutor
    with ProcessPoolExecutor(5) as pool:
        r = dict(zip(JOBS, pool.map(run, JOBS)))
    low = np.concatenate([r["broad0"], r["broad1"], r["citrus0"], r["citrus1"]], 1)
    high = np.concatenate([r["pear0"], r["pear1"], r["pine0"], r["pine1"]], 1)
    for k in r:
        if r[k].shape[-1] == 4:
            print(k, "cobertura", round(float((r[k][..., 3] > 0.42).mean()), 2))
    save(np.concatenate([low, high], 0), "copas.png")
    save(r["carpet"], "miolo.png")
    save(r["bark"], "casca.png")
