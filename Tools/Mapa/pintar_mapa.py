"""Paint the in-game map of a region from the ground the game builds.

Usage: python Tools/Mapa/pintar_mapa.py [region id] [--rapido]
Samples the region with the game's own terrain code (Mapa.csproj), then paints relief, water, paths, woods and
landmarks as an illustrated map seen from above; a sea gets its beaches and depths, a closed range its mountains. Writes Resources/World/Maps/<id>.png: the region plus a margin
of MARGIN meters that dissolves into the paper of the map screen (a neighbor region simply covers it).
"""
import csv
import json
import math
import os
import subprocess
import sys
import tempfile
from pathlib import Path

import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageFilter

# MAPA_RAIZ and MAPA_PROJETO point the painter at another checkout and sampler (a working copy under test).
ROOT = Path(os.environ.get('MAPA_RAIZ') or Path(__file__).resolve().parents[2])
RES = ROOT / 'Zeldexile/Assets/Zeldexile/Resources/World'
MARGIN = 48.0
STEP = 0.5
QUICK = '--rapido' in sys.argv
SIZE = 2048 if QUICK else 4096
NAMES = [a for a in sys.argv[1:] if not a.startswith('--')]
REGION = NAMES[0] if NAMES else 'vale_inicial'

INK = np.array([62, 50, 44], 'f') / 255


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def rgb(h):
    return np.array([int(h[i:i + 2], 16) for i in (0, 2, 4)], 'f') / 255


def blur(a, r):
    """Gaussian blur of a float field (three box passes; Pillow only blurs 8-bit pictures)."""
    n = max(1, round(r * 0.97))
    out = a.astype('f')
    for _ in range(3):
        for axis in (0, 1):
            pad = [(0, 0), (0, 0)]
            pad[axis] = (n + 1, n)
            c = np.cumsum(np.pad(out, pad, 'edge'), axis, dtype='d')
            hi, lo = [slice(None)] * 2, [slice(None)] * 2
            hi[axis], lo[axis] = slice(2 * n + 1, None), slice(None, -2 * n - 1)
            out = ((c[tuple(hi)] - c[tuple(lo)]) / (2 * n + 1)).astype('f')
    return out


def over(base, colour, alpha):
    base += (np.asarray(colour, 'f') - base) * alpha[..., None]


def noise(g, cells, seed, octaves=4):
    """Soft fractal noise, 0..1, the size of the picture. A square is made and cut, so a long region keeps the grain round."""
    n = max(g.w, g.h)
    rng = np.random.default_rng(seed)
    total, weight = np.zeros((n, n), 'f'), 0
    for o in range(octaves):
        c = cells * 2 ** o + 3
        layer = Image.fromarray(rng.random((c, c)).astype('f'), 'F').resize((n, n), Image.Resampling.BICUBIC)
        total += np.asarray(layer, 'f') * 0.5 ** o
        weight += 0.5 ** o
    total /= weight
    lo, hi = np.percentile(total, (1, 99))
    return np.clip((total - lo) / (hi - lo), 0, 1)[:g.h, :g.w]


def neighbour(data):
    """The region this one is joined to by its north side: the land by the shared line depends on it."""
    for file in sorted((RES / 'Regions').glob('*.json')):
        other = json.loads(file.read_text(encoding='utf-8'))
        if other['id'] != data['id'] and other['originX'] == data['originX'] and other['originZ'] == data['originZ'] + data['sizeV']:
            return [str(file)]
    return []


class Ground:
    """The sampled fields at the size of the picture."""

    def __init__(self, data):
        self.data = data
        folder = Path(tempfile.gettempdir()) / 'exzel-mapa' / REGION
        subprocess.run(['dotnet', 'run', '--project', os.environ.get('MAPA_PROJETO') or str(ROOT / 'Tools/Mapa'), '-c', 'Release', '--',
                        str(RES / f'Regions/{REGION}.json'), str(folder), str(MARGIN), str(STEP)] + neighbour(data), check=True)
        across, down = (int(v) for v in (folder / 'grade.csv').read_text().split(',')[:2])
        self.folder, self.shape = folder, (down, across)
        self.w = SIZE
        self.px = SIZE / (data['sizeU'] + 2 * MARGIN)      # pixels per meter
        # Both sides in whole blocks of 4 pixels, which the compression of the game asks for.
        self.h = 4 * round((data['sizeV'] + 2 * MARGIN) * self.px / 4)
        self.area = data['sizeU'] * data['sizeV'] / 1e6    # km2
        self.sea = bool((data.get('lake') or {}).get('sea'))
        self.plants = list(csv.DictReader(open(folder / 'plantas.csv')))

    def __getattr__(self, name):
        raw = np.fromfile(self.folder / f'{name}.f32', '<f4').reshape(self.shape)
        # Distances stop counting at some reach: flatten them there, or resampling rings at the jump.
        top = 12 if name in ('riacho', 'trilha') else 999
        raw = np.clip(np.nan_to_num(raw, nan=top, posinf=top, neginf=-999), -999, top)
        value = np.asarray(Image.fromarray(raw, 'F').resize((self.w, self.h), Image.Resampling.BICUBIC), 'f')
        if name == 'lago':
            # The game's shore has straight stretches; a pen rounds them and trembles a little.
            value = blur(value, 4.5 * self.px) + (noise(self, 60, 51, 3) - 0.5) * 2.4
        elif name == 'riacho':
            value = blur(self.leaving(value), 1.6 * self.px)
        elif name in ('mata', 'bosque') and neighbour(self.data):
            # Beyond the shared line the woods of this side are only a guess: they thin out instead of ending in a ruled edge.
            beyond = (MARGIN - np.arange(self.h, dtype='f') / self.px)[:, None]
            value = value * smooth(36, 10, beyond + (noise(self, 40, 61, 3) - 0.5) * 16)
        setattr(self, name, value)
        return value

    def leaving(self, field):
        """Streams that cross the region's edge keep flowing through the margin."""
        y, x = np.mgrid[0:self.h, 0:self.w].astype('f')
        for s in self.data['streams']:
            if s.get('mouth') not in ('norte', 'sul', 'leste', 'oeste'):
                continue
            a, b = s['points'][-2], s['points'][-1]
            run = math.hypot(b['u'] - a['u'], b['v'] - a['v'])
            du, dv = (b['u'] - a['u']) / run, (b['v'] - a['v']) / run
            px, py = self.at(b['u'], b['v'])
            along = np.clip(((x - px) * du - (y - py) * dv) / self.px, -2, 90)
            away = np.hypot(x - px - along * du * self.px, y - py + along * dv * self.px) / self.px
            field = np.minimum(field, away - b.get('width', 4) / 2)
        return field

    def at(self, u, v):
        return (u + MARGIN) * self.px, (self.data['sizeV'] + MARGIN - v) * self.px

    def read(self, field, u, v):
        x, y = self.at(u, v)
        return field[min(max(int(y), 0), self.h - 1), min(max(int(x), 0), self.w - 1)]


# ------------------------------------------------------------------ ground

def paint_ground(g):
    px = g.px
    wash, stain, grain = noise(g, 5, 3), noise(g, 16, 5), noise(g, 420, 7, 2)
    h = g.altura
    art = np.empty((g.h, g.w, 3), 'f')
    art[:] = rgb('b3c877')
    over(art, rgb('c6cd83'), smooth(0.45, 0.95, wash) * 0.75)
    over(art, rgb('9cbb6b'), smooth(0.5, 0.95, stain) * 0.5)
    # Higher ground dries toward straw and pale stone.
    over(art, rgb('cfc98a'), smooth(26, 58, h + (stain - 0.5) * 14) * 0.75)
    over(art, rgb('ddd2a8'), smooth(58, 100, h + (stain - 0.5) * 16) * 0.8)
    over(art, rgb('c2cd78'), smooth(0.3, 0.8, g.pomar) * 0.65)
    edge = (stain - 0.5) * 0.35
    over(art, rgb('7fa75c'), smooth(0.2, 0.75, g.bosque + edge) * 0.85)
    # The old forest is a deeper green than the woods; tall grass ripens to straw; a blush under the flowering groves.
    over(art, rgb('5d9159'), smooth(0.25, 0.8, g.mata + edge) * 0.8)
    over(art, rgb('d9d98c'), smooth(0.3, 0.85, g.capinzal + edge) * 0.6)
    over(art, rgb('e9cfc0'), smooth(0.3, 0.9, g.florada + edge) * 0.32)
    over(art, rgb('d3d58b'), smooth(0.35, 0.9, g.flores + edge) * 0.35)
    if g.sea:
        # Dry sand up to the dune, pale straw where the restinga holds it.
        over(art, rgb('d5d69c'), smooth(0.25, 0.8, g.restinga + edge) * 0.7)
        over(art, rgb('f3e2b3'), smooth(0.2, 0.62, g.areia + edge * 0.6))
        over(art, rgb('dcc48c'), smooth(0.3, 0.7, g.areia) * smooth(6, 0.5, g.lago) * 0.55)
    else:
        over(art, rgb('efdba6'), smooth(0.25, 0.7, g.praia) * smooth(17, 5, g.lago))

    # Relief: light from the north-west over a softened height, a broad wash and a finer one.
    def shade(radius, gain):
        s = blur(h, radius * px)
        gy, gx = np.gradient(s, 1 / px)
        return np.tanh((gx + gy) * gain)
    light = shade(7, 1.5) * 0.6 + shade(1.6, 0.8) * 0.4
    lit, dark = np.clip(light, 0, 1)[..., None], np.clip(-light, 0, 1)[..., None]
    art[:] = 1 - (1 - art) * (1 - lit * 0.34)
    art *= 1 - dark * (1 - rgb('7d86a0')) * 0.82

    # Cliffs: bare limestone, inked at the brink, hatched down the face.
    soft = blur(h, 0.7 * px)
    gy, gx = np.gradient(soft, 1 / px)
    steep = np.hypot(gx, gy)
    dry = smooth(0.5, 3, g.lago) * smooth(0.3, 2.5, g.riacho)
    cliff = smooth(0.75, 1.25, blur(steep, 0.5 * px)) * dry
    stone = (rgb('dcdad2') + (rgb('8b8c9c') - rgb('dcdad2')) * smooth(0.0, 0.75, -light)[..., None]) * (0.93 + 0.14 * stain[..., None])
    art += (stone - art) * (cliff * 0.94)[..., None]
    over(art, rgb('d8cfae'), smooth(0.55, 0.95, g.rocha + edge) * 0.32 * (1 - cliff))
    return art, light, cliff, gx, gy, soft, grain


def hatch(g, art, cliff, gx, gy):
    """Short strokes falling down every rock face, as on an engraved map."""
    k = 2
    ink = Image.new('L', (g.w * k, g.h * k))
    d = ImageDraw.Draw(ink)
    rng = np.random.default_rng(11)
    cell = 2.1 * g.px
    for j in range(int(g.h / cell)):
        for i in range(int(g.w / cell)):
            x, y = (i + rng.random()) * cell, (j + rng.random()) * cell
            xi, yi = int(x), int(y)
            if xi >= g.w or yi >= g.h or cliff[yi, xi] < 0.45:
                continue
            length = rng.uniform(2.2, 4.6) * g.px
            points = [(x, y)]
            for _ in range(5):
                xi, yi = int(points[-1][0]), int(points[-1][1])
                if not (0 <= xi < g.w and 0 <= yi < g.h) or cliff[yi, xi] < 0.2:
                    break
                n = math.hypot(gx[yi, xi], gy[yi, xi]) + 1e-5
                points.append((points[-1][0] - gx[yi, xi] / n * length / 5, points[-1][1] - gy[yi, xi] / n * length / 5))
            if len(points) > 2:
                shade = 150 if gx[yi if yi < g.h else 0, xi if xi < g.w else 0] + gy[min(yi, g.h - 1), min(xi, g.w - 1)] < 0 else 96
                d.line([(a * k, b * k) for a, b in points], fill=shade, width=max(1, round(0.34 * g.px * k)), joint='curve')
    over(art, INK, np.asarray(ink.resize((g.w, g.h), Image.Resampling.LANCZOS), 'f') / 255)
    # The brink: where the face starts below flat ground, a firm uneven line.
    upper = blur(cliff, 0.9 * g.px)
    line = np.exp(-((upper - 0.5) / 0.17) ** 2) * smooth(0.02, 0.3, np.hypot(*np.gradient(upper)) * g.px)
    over(art, INK, line * 0.62)


def paint_water(g, art, wash):
    px = g.px
    lake = -g.lago
    wet = smooth(-0.35, 0.35, lake)
    if g.sea:
        # Tints follow the real depth: the wading sand, the bar, the slope and the open sea.
        # A brush does not stop at the edge of a hole under a cliff, so the depth is softened.
        down = 0.3 * blur(-g.altura, 3 * px) + 0.7 * blur(np.maximum(-g.altura, -2), 15 * px) + (wash - 0.5) * 1.6
        water = rgb('c3ebdc') + (rgb('7ccfcb') - rgb('c3ebdc')) * smooth(0.3, 2.4, down)[..., None]
        water += (rgb('3f9db3') - water) * smooth(2.2, 7, down)[..., None]
        water += (rgb('2a7698') - water) * smooth(7, 14, down)[..., None]
        water += (rgb('235f86') - water) * (smooth(13, 21, down) * 0.8)[..., None]
    else:
        deep = smooth(2, 62, lake + (wash - 0.5) * 12)
        water = rgb('a8dcd2') + (rgb('3f97ad') - rgb('a8dcd2')) * deep[..., None]
        water += (rgb('2c7896') - water) * (smooth(48, 92, lake) * 0.7)[..., None]
    water *= 0.965 + 0.07 * wash[..., None]
    art += (water - art) * wet[..., None]
    # Coast lines that fade toward the middle, broken where a brush would lift.
    lift = noise(g, 26, 21, 2)
    for k, (at, strength) in enumerate([(3.2, 0.75), (7.4, 0.55), (13, 0.4), (20.5, 0.26), (30, 0.15)]):
        wave = at + (lift - 0.5) * 2.6
        over(art, rgb('eefaf3'), np.exp(-((lake - wave) / (0.5 + k * 0.05)) ** 2) * strength * smooth(0.22, 0.45, lift) * wet)
    shore = np.exp(-((lake - 0.1) / 0.62) ** 2)
    over(art, rgb('2f5560'), shore * 0.82)

    run = g.riacho
    channel = smooth(0.95, 0.15, run) * smooth(0.3, 1.2, g.lago + 1.2)
    bank = smooth(2.4, 1.3, run) * smooth(0.5, 1.6, g.lago)
    over(art, rgb('3a6570'), bank * 0.78)
    over(art, rgb('6fbfc9'), channel)
    over(art, rgb('c9efe9'), channel * smooth(-0.4, -1.4, run) * 0.6)
    over(art, rgb('f6fdfa'), channel * smooth(0.25, 0.7, g.queda) * 0.85)


def route(g, path):
    """A path's line in pixels, with its corners rounded and its open ends carried across the region's edge."""
    pts = [(p['u'], p['v']) for p in path['points']]
    loop = path.get('loop')
    if not loop:
        for end, inner in ((0, 1), (-1, -2)):
            (u, v), (a, b) = pts[end], pts[inner]
            if min(u, v) <= 0.5 or u >= g.data['sizeU'] - 0.5 or v >= g.data['sizeV'] - 0.5:
                n = math.hypot(u - a, v - b)
                far = (u + (u - a) / n * 60, v + (v - b) / n * 60)
                pts = [far] + pts if end == 0 else pts + [far]
    elif pts[0] == pts[-1]:
        pts.pop()
    joints = [(q['u'], q['v']) for other in g.data['paths'] if other is not path for q in (other['points'][0], other['points'][-1])]
    out = [] if loop else [pts[0]]
    for k in range(len(pts)) if loop else range(1, len(pts) - 1):
        before, here, after = pts[k - 1], pts[k], pts[(k + 1) % len(pts)]
        if any(math.dist(here, q) < 4 for q in joints):
            out.append(here)      # another path starts here: keep the corner where it meets
            continue
        ends = []
        for other in (before, after):
            n = math.hypot(other[0] - here[0], other[1] - here[1])
            cut = min(11, n / 2) / n
            ends.append((here[0] + (other[0] - here[0]) * cut, here[1] + (other[1] - here[1]) * cut))
        for s in range(7):
            s /= 6
            out.append(tuple((1 - s) ** 2 * ends[0][i] + 2 * s * (1 - s) * here[i] + s * s * ends[1][i] for i in (0, 1)))
    out.append(out[0] if loop else pts[-1])
    return [g.at(*p) for p in out]


def paint_paths(g, art):
    """Main roads solid, trails narrower, accesses as a dotted walk."""
    k, px = 2, g.px
    wide = {'principal': 6.4, 'secundaria': 4.4, 'acesso': 3.2}
    sheets = []
    for grow in (1.9, 0.0, -2.6):
        im = Image.new('L', (g.w * k, g.h * k))
        d = ImageDraw.Draw(im)
        for path in g.data['paths']:
            size = wide[path['kind']] + grow
            if size <= 0.8:
                continue
            line = [(x * k, y * k) for x, y in route(g, path)]
            r = size * px * k / 2
            if path['kind'] == 'acesso':
                left = 0.0
                for a, b in zip(line, line[1:]):
                    n = math.hypot(b[0] - a[0], b[1] - a[1])
                    while left <= n:
                        x, y = a[0] + (b[0] - a[0]) * left / n, a[1] + (b[1] - a[1]) * left / n
                        d.ellipse((x - r, y - r, x + r, y + r), fill=255)
                        left += 6.2 * px * k
                    left -= n
                continue
            d.line(line, fill=255, width=round(2 * r), joint='curve')
            for x, y in (line[0], line[-1]):
                d.ellipse((x - r, y - r, x + r, y + r), fill=255)
        sheets.append(np.asarray(im.resize((g.w, g.h), Image.Resampling.LANCZOS), 'f') / 255)
    dry = smooth(0.2, 1.4, g.lago)
    over(art, rgb('6f4d31'), sheets[0] * 0.85 * dry)
    over(art, rgb('f9eabf'), sheets[1] * dry)
    over(art, rgb('e6c98f'), sheets[2] * 0.45 * dry)


def tufts(g, art_img, cliff):
    """Pen strokes of grass over the open fields."""
    k, px = 2, g.px
    im = Image.new('L', (g.w * k, g.h * k))
    d = ImageDraw.Draw(im)
    rng = np.random.default_rng(23)
    half = round(2600 * g.area)
    for i in range(half + half):
        u, v = rng.uniform(-30, g.data['sizeU'] + 30), rng.uniform(-30, g.data['sizeV'] + 30)
        lush = g.read(g.capinzal, u, v)
        # The second half of the strokes only falls on the tall-grass fields, which so read thicker.
        if i >= half and rng.random() > lush * 0.5:
            continue
        if (g.read(g.bosque, u, v) > 0.35 or g.read(g.trilha, u, v) < 7 or g.read(g.riacho, u, v) < 5 or g.read(g.lago, u, v) < 14
                or g.read(cliff, u, v) > 0.05 or rng.random() < 0.45 * g.read(g.pomar, u, v)):
            continue
        x, y = (c * k for c in g.at(u, v))
        s = rng.uniform(0.8, 1.25) * px * k * (1 + 0.35 * lush)
        for lean, tall in ((-1.15, 1.7), (-0.35, 2.7), (0.45, 2.4), (1.2, 1.5)):
            d.line([(x + lean * s * 0.45, y), (x + lean * s * 0.7, y - tall * s * 0.55), (x + lean * s * 1.25, y - tall * s)],
                   fill=215, width=max(1, round(0.36 * px * k)), joint='curve')
    mask = im.resize((g.w, g.h), Image.Resampling.LANCZOS)
    art_img.paste((92, 122, 62), mask=mask.point(lambda a: int(a * 0.72)))


# ------------------------------------------------------------------ stamps

# Round crowns: the colour of the trunk and the tones (shade, body, light) a tree of the kind may take.
CROWNS = {
    'copa': ('8a6240', [('4f7d43', '6f9f4e', '96bd5f'), ('466f45', '62924d', '8ab05c'), ('5d8541', '83a94c', 'abc765')]),
    'copa_escura': ('6b4a32', [('3c6a3f', '55874a', '7aa657'), ('40703f', '5b8d48', '82ab55')]),
    'copa_clara': ('a39a84', [('6a9448', '96bb55', 'c4d977'), ('739a4c', '9dbf5a', 'c9db80')]),
    'flor_rosa': ('4a3630', [('b0537c', 'e98fb2', 'fcd0de'), ('a94a78', 'e283ac', 'f9c6d8')]),
    'flor_amarela': ('7a6a55', [('b98a1e', 'f0c63c', 'fbe793'), ('b4841c', 'ecc034', 'f9e38a')]),
    'flor_lilas': ('5a463c', [('6a5aa8', '9a8ad8', 'cdc3f2')]),
    'flor_palida': ('5a4a42', [('c07a98', 'f0b4c8', 'fde2ea')]),
    'cobre': ('6b4a32', [('8a4a34', 'c47a54', 'e8ab80')]),
    'flor_roxa': ('5a463c', [('7a3a94', 'ab66c8', 'dcaaea')]),
    'flor_vermelha': ('8b7e6c', [('a8321c', 'e2592c', 'f7a05a')]),
}

def blob(d, x, y, r, fill, rng, bumps=9, rough=0.12):
    pts = []
    for k in range(bumps * 6):
        a = k / (bumps * 6) * math.tau
        rr = r * (1 - rough + rough * abs(math.sin(a * bumps / 2 + x)) * 1.7)
        pts.append((x + math.cos(a) * rr, y + math.sin(a) * rr))
    d.polygon(pts, fill=fill)


def stamp(kind, size, seed):
    """One small illustrated thing, drawn large and reduced. Anchored at the bottom centre."""
    rng = np.random.default_rng(seed)
    n = 320
    im = Image.new('RGBA', (n, n))
    d = ImageDraw.Draw(im)
    c = lambda h, a=255: tuple(int(h[i:i + 2], 16) for i in (0, 2, 4)) + (a,)
    ink = (58, 52, 40, 255)
    mid = n / 2

    def crown(lobes, dark, body, lightc, grow):
        for x, y, r in lobes:
            blob(d, x, y, r + grow, ink, rng)
        for x, y, r in lobes:
            blob(d, x, y, r, c(dark), rng)
        for x, y, r in lobes:
            blob(d, x - r * 0.10, y - r * 0.13, r * 0.86, c(body), rng)
        for x, y, r in lobes:
            blob(d, x - r * 0.27, y - r * 0.32, r * 0.5, c(lightc), rng, 7)

    if kind == 'ancia':
        # Araucaria: a thick trunk with roots, limbs raised like candelabra and a flat parasol of round heads.
        wood, lit = c('6f4b31'), c('97704a')
        for grow, fill in ((7, ink), (0, wood)):
            d.polygon([(mid - 44 - grow, 304), (mid - 18 - grow, 262), (mid - 11 - grow, 120), (mid + 11 + grow, 120), (mid + 18 + grow, 262), (mid + 44 + grow, 304), (mid + 16, 296), (mid, 306), (mid - 16, 296)], fill=fill)
            for s in (-1, 1):
                for reach, y0, y1 in ((122, 186, 104), (88, 168, 92), (54, 152, 84)):
                    pts = [(mid + s * reach * t, y0 - (y0 - y1) * t ** 2.6) for t in np.linspace(0, 1, 14)]
                    d.line(pts, fill=fill, width=9 + grow * 2, joint='curve')
        d.polygon([(mid - 14, 262), (mid - 8, 130), (mid - 1, 130), (mid - 3, 268)], fill=lit)
        j = lambda a: rng.uniform(-a, a)
        crown([(mid + x + j(4), y + j(4), r) for x, y, r in ((-118, 104, 27), (118, 102, 27), (-76, 108, 28), (78, 108, 28), (-34, 110, 27), (36, 110, 27),
               (-92, 78, 28), (92, 76, 28), (-50, 76, 30), (50, 74, 30), (0, 82, 30), (-58, 52, 26), (58, 50, 26), (-20, 46, 28), (22, 46, 28))],
              '3f6e3c', '5f9445', '9abd5c', 7)
    elif kind in CROWNS:
        wood, tones = CROWNS[kind]
        d.polygon([(mid - 15, 300), (mid - 10, 190), (mid + 10, 190), (mid + 15, 300)], fill=ink)
        d.polygon([(mid - 8, 295), (mid - 5, 190), (mid + 4, 190), (mid + 7, 295)], fill=c(wood))
        tones = tones[seed % len(tones)]
        j = lambda a: rng.uniform(-a, a)
        crown([(mid - 52 + j(8), 168 + j(8), 52), (mid + 54 + j(8), 172 + j(8), 50), (mid + j(10), 190, 54), (mid - 30 + j(8), 108 + j(8), 54),
               (mid + 32 + j(8), 112 + j(8), 52), (mid + j(8), 72 + j(6), 46)], *tones, 8)
    elif kind in ('laranja', 'pera'):
        d.polygon([(mid - 13, 300), (mid - 9, 210), (mid + 9, 210), (mid + 13, 300)], fill=ink)
        d.polygon([(mid - 6, 295), (mid - 4, 210), (mid + 3, 210), (mid + 6, 295)], fill=c('946c46'))
        tones = ('5e8f3e', '84b34b', 'b3d068') if kind == 'laranja' else ('6d9447', '9abb58', 'c6d67e')
        crown([(mid - 42, 180, 52), (mid + 42, 180, 52), (mid, 128, 64)], *tones, 9)
        for x, y in ((-60, 182), (-18, 206), (30, 190), (64, 170), (-28, 142), (22, 120), (2, 166), (44, 218)):
            x, y = mid + x + rng.uniform(-9, 9), y + rng.uniform(-9, 9)
            d.ellipse((x - 14, y - 14, x + 14, y + 14), fill=c('9c4a1c' if kind == 'laranja' else '93762a'))
            d.ellipse((x - 11, y - 12, x + 9, y + 8), fill=c('f8962f' if kind == 'laranja' else 'f4da62'))
    elif kind == 'palmeira':
        # A slim bowed trunk and a star of arching fronds.
        lean = (seed % 3 - 1) * 26
        trunk = [(mid - lean * 0.9 * (1 - t) ** 2 + lean * 0.25, 302 - 190 * t) for t in np.linspace(0, 1, 12)]
        top = trunk[-1]
        d.line(trunk, fill=ink, width=26, joint='curve')
        d.line(trunk, fill=c('a3875c'), width=13, joint='curve')
        fronds = []
        for a in (-168, -138, -108, -74, -44, -12, 22, 200):
            a = math.radians(a + rng.uniform(-7, 7))
            reach = rng.uniform(104, 126)
            pts = []
            for t in np.linspace(0, 1, 9):
                x = top[0] + math.cos(a) * reach * t
                y = top[1] + math.sin(a) * reach * t + 78 * t * t
                pts.append((x, y))
            fronds.append(pts)
        for grow, colour, wide in ((0, ink, 40), (0, c('3f7d43'), 25), (0, c('79b04c'), 11)):
            for pts in fronds:
                d.line(pts, fill=colour, width=wide, joint='curve')
                d.ellipse((pts[-1][0] - wide / 2, pts[-1][1] - wide / 2, pts[-1][0] + wide / 2, pts[-1][1] + wide / 2), fill=colour)
        for x, y in ((-12, 16), (10, 20), (0, 6)):
            d.ellipse((top[0] + x - 15, top[1] + y - 15, top[0] + x + 15, top[1] + y + 15), fill=ink)
            d.ellipse((top[0] + x - 9, top[1] + y - 10, top[0] + x + 8, top[1] + y + 7), fill=c('8a6a3a'))
    elif kind == 'araucaria':
        # A straight dark trunk and whorls of level limbs, each ending in a round tuft: the young araucaria.
        d.polygon([(mid - 13, 302), (mid - 7, 70), (mid + 7, 70), (mid + 13, 302)], fill=ink)
        d.polygon([(mid - 6, 297), (mid - 3, 76), (mid + 2, 76), (mid + 5, 297)], fill=c('6f4b31'))
        lobes = []
        for y, reach in ((170, 112), (122, 92), (78, 64)):
            for s in (-1, 1):
                for grow, fill in ((8, ink), (0, c('6f4b31'))):
                    d.line([(mid, y + 20), (mid + s * reach * 0.6, y + 14), (mid + s * reach, y - 6)], fill=fill, width=7 + grow, joint='curve')
                lobes += [(mid + s * reach, y - 12, 30), (mid + s * reach * 0.5, y - 2, 27)]
        lobes.append((mid, 48, 34))
        crown(lobes, '3f6e3c', '5f9445', '9abd5c', 7)
    elif kind == 'pinheiro':
        d.rectangle((mid - 11, 250, mid + 11, 302), fill=ink)
        d.rectangle((mid - 5, 250, mid + 5, 297), fill=c('7a5636'))
        tiers = [(262, 84, 112), (204, 69, 100), (148, 54, 92), (96, 37, 72)]
        for grow, colour in ((9, None), (0, '3f6f55')):
            for base, half, tall in tiers:
                d.polygon([(mid - half - grow, base + grow * 0.6), (mid, base - tall - grow * 1.5), (mid + half + grow, base + grow * 0.6),
                           (mid, base + 13 + grow)], fill=ink if colour is None else c(colour))
        for base, half, tall in tiers:
            d.polygon([(mid - half * 0.9, base - 2), (mid, base - tall + 4), (mid + half * 0.12, base + 4)], fill=c('5d9166'))
    elif kind == 'pedra':
        body = [(70, 272), (92, 178), (142, 138), (204, 152), (250, 214), (256, 276), (160, 296)]
        d.polygon([(mid + (x - mid) * 1.1, 220 + (y - 220) * 1.12) for x, y in body], fill=ink)
        d.polygon(body, fill=c('b9ad93'))
        d.polygon([(70, 272), (92, 178), (142, 138), (204, 152), (168, 206), (150, 290)], fill=c('ece0c4'))
        d.polygon([(142, 138), (204, 152), (168, 206)], fill=c('fbf3dd'))
    elif kind == 'montanha':
        # A massif of a closed range: broken shoulders, lit to the north-west and hatched in the shade, moss at the foot.
        shift = rng.uniform(-34, 34)
        def flank(x1, y0):
            pts, y = [], y0
            for t in (0.16, 0.34, 0.40, 0.62, 0.70, 0.88):
                pts.append((mid + shift * (1 - t) + (x1 - mid) * (t ** 0.74) * rng.uniform(0.86, 1.08), y0 + (300 - y0) * (t ** 1.12) * rng.uniform(0.94, 1.05)))
            return pts
        crown = rng.uniform(58, 84)
        saw = [(mid + shift - 30, crown + rng.uniform(10, 26)), (mid + shift - 14, crown), (mid + shift + 2, crown + rng.uniform(12, 22)), (mid + shift + 15, crown + rng.uniform(2, 12)), (mid + shift + 32, crown + rng.uniform(20, 34))]
        west, east = flank(10, crown + 18), flank(310, crown + 26)
        body = [(6, 300)] + west[::-1] + saw + east + [(314, 300)]
        d.line(body, fill=ink, width=13, joint='curve')
        d.polygon(body, fill=c('d3cfc2'))
        ridge = [saw[3]]
        for y in (118, 158, 206, 250, 300):
            ridge.append((ridge[-1][0] + rng.uniform(-18, 30), y))
        d.polygon(ridge + [(314, 300)] + east[::-1] + [saw[4]], fill=c('91919f'))
        d.polygon([saw[1], saw[2], ridge[1], ridge[2], (ridge[2][0] - 40, 190), (ridge[1][0] - 34, 132)], fill=c('ece8db'))
        gully = [(mid + shift - 26, crown + 34)]
        for y in (140, 184, 236):
            gully.append((gully[-1][0] - rng.uniform(8, 30), y))
        d.polygon(gully + [(gully[-1][0] + 20, 232), (gully[-2][0] + 13, 186), (gully[-3][0] + 9, 140)], fill=c('aaa7a4'))
        for k in range(12):
            t = 0.14 + k * 0.07
            x0 = ridge[0][0] + 6 + (300 - ridge[0][0]) * t ** 0.85 * rng.uniform(0.35, 0.86)
            y0 = crown + 34 + (262 - crown) * t * rng.uniform(0.78, 0.98)
            d.line([(x0, y0), (x0 + 8 + 9 * t, y0 + 16 + 14 * t)], fill=ink[:3] + (120,), width=4)
        for k in range(7):
            t = 0.2 + k * 0.11
            x0, y0 = mid + shift - 20 - 100 * t * rng.uniform(0.5, 1.1), crown + 40 + 190 * t * rng.uniform(0.85, 1)
            d.line([(x0, y0), (x0 - 7, y0 + 15)], fill=ink[:3] + (85,), width=4)
        d.line(ridge[:4], fill=ink[:3] + (150,), width=4, joint='curve')
        for x in range(10, 312, 26):
            r = rng.uniform(10, 17)
            blob(d, x + rng.uniform(-6, 6), 299 - rng.uniform(0, 5), r, c('6f9560' if x < mid else '587a58'), rng, 6)
    elif kind == 'ruinas':
        for x, y, w in ((66, 250, 30), (254, 250, 30), (112, 286, 24), (206, 286, 24)):
            d.rounded_rectangle((x - w - 7, y - 22, x + w + 7, y + 16), 8, fill=ink)
            d.rounded_rectangle((x - w, y - 15, x + w, y + 9), 5, fill=c('cfc6b2'))
        for grow, colour in ((9, ink), (0, c('e3d8bd'))):
            d.arc((52 - grow, 30 - grow, 268 + grow, 246 + grow), 128, 52, fill=colour, width=34 + 2 * grow)
            d.arc((108 - grow, 86 - grow, 212 + grow, 190 + grow), 0, 360, fill=ink if grow else c('e0a63f'), width=12 + 2 * grow)
        d.arc((52, 30, 268, 246), 128, 235, fill=c('fbf4df'), width=13)
        d.ellipse((144, 122, 176, 154), fill=ink)
        d.ellipse((150, 128, 170, 148), fill=c('58cfc6'))
    elif kind in ('taberna', 'casarao', 'paiol'):
        roof, lit = {'taberna': ('b8552c', 'e08243'), 'casarao': ('8e3b2c', 'c25a3e'), 'paiol': ('6d5138', '94704b')}[kind]
        wall, shade = {'taberna': ('cfc6b2', '9c9484'), 'casarao': ('ecc45c', 'b98f3a'), 'paiol': ('a97c50', '7c5836')}[kind]
        front = [(52, 176), (150, 176), (150, 286), (52, 286)]
        side = [(150, 176), (276, 160), (276, 262), (150, 286)]
        d.polygon([(34, 184), (100, 66), (228, 50), (296, 158), (286, 274), (150, 298), (42, 296)], fill=ink)
        d.polygon(side, fill=c(wall))
        d.polygon([(52, 176), (101, 88), (150, 176)], fill=c(shade))
        d.polygon(front, fill=c(shade))
        d.polygon([(101, 74), (226, 60), (286, 158), (156, 178)], fill=c(roof))
        d.polygon([(101, 74), (226, 60), (240, 84), (116, 100)], fill=c(lit))
        d.line([(101, 74), (46, 180)], fill=c(lit), width=12)
        for i in range(1, 5):
            a = i / 5
            d.line([(101 + 125 * a, 74 - 14 * a), (156 + 130 * a, 178 - 20 * a)], fill=ink[:3] + (90,), width=4)
        d.polygon([(196, 208), (224, 204), (224, 270), (196, 275)], fill=c('2c6f78' if kind != 'paiol' else '3b2a1d'))
        for x in (166, 240):
            d.polygon([(x, 206), (x + 20, 203), (x + 20, 230), (x, 233)], fill=c('ffe9a8'))
        d.ellipse((88, 196, 114, 226), fill=c('ffe9a8'))
        if kind != 'paiol':
            d.rectangle((196, 22, 224, 74), fill=ink)
            d.rectangle((201, 28, 219, 74), fill=c('b9ad93'))
    elif kind == 'gruta':
        d.polygon([(22, 292), (40, 168), (96, 84), (176, 54), (250, 104), (296, 212), (304, 292)], fill=ink)
        d.polygon([(34, 284), (50, 172), (102, 94), (176, 66), (242, 112), (286, 214), (292, 284)], fill=c('b9ad93'))
        d.polygon([(50, 172), (102, 94), (176, 66), (170, 118), (112, 156), (84, 240)], fill=c('ece0c4'))
        d.polygon([(96, 288), (104, 208), (148, 152), (204, 162), (236, 220), (240, 288)], fill=ink)
        d.polygon([(112, 288), (120, 214), (154, 170), (198, 178), (222, 226), (226, 288)], fill=c('17363d'))
        for x, y in ((140, 214), (166, 232), (194, 216)):
            d.polygon([(x - 11, 176), (x + 11, 176), (x, y)], fill=c('ece0c4'))
        d.ellipse((150, 252, 190, 286), fill=c('e9973a'))
        d.ellipse((160, 262, 180, 284), fill=c('ffe9a8'))
    elif kind == 'sete_sinos':
        body = [(38, 292), (38, 176), (70, 170), (76, 112), (112, 106), (120, 60), (160, 28), (200, 62), (208, 108), (240, 126), (246, 190), (272, 214), (284, 292)]
        d.polygon([(160 + (x - 160) * 1.09, 164 + (y - 164) * 1.06) for x, y in body], fill=ink)
        d.polygon(body, fill=c('dcd0b4'))
        d.polygon([(38, 292), (38, 176), (70, 170), (76, 112), (112, 106), (120, 60), (160, 28), (160, 52), (134, 74), (128, 120), (92, 128), (86, 184), (56, 190), (56, 292)], fill=c('fbf4df'))
        d.rectangle((44, 168, 262, 178), fill=c('a99c80'))
        d.rectangle((78, 106, 240, 114), fill=c('a99c80'))
        for x, w, y in ((160, 26, 206), (88, 17, 226), (232, 17, 232)):
            d.pieslice((x - w, y - w, x + w, y + w), 180, 360, fill=ink)
            d.rectangle((x - w, y, x + w, 292), fill=ink)
        for x, y in ((104, 144), (142, 142), (180, 142), (218, 146), (144, 90), (178, 90), (160, 58)):
            d.pieslice((x - 11, y - 14, x + 11, y + 8), 180, 360, fill=ink)
            d.rectangle((x - 11, y - 3, x + 11, y + 14), fill=ink)
        for x, y in ((104, 146), (178, 92)):
            d.ellipse((x - 7, y - 9, x + 7, y + 9), fill=c('e0a63f'))
    elif kind == 'acampamento':
        d.polygon([(mid, 62), (26, 262), (294, 262)], fill=ink)
        d.polygon([(mid, 84), (44, 252), (112, 252)], fill=c('2c8f93'))
        d.polygon([(mid, 84), (112, 252), (208, 252)], fill=c('f0dfb4'))
        d.polygon([(mid, 84), (208, 252), (276, 252)], fill=c('1f6f7a'))
        d.polygon([(mid, 132), (132, 252), (188, 252)], fill=c('4a3427'))
        d.line([(mid, 84), (mid, 34)], fill=ink, width=10)
        d.polygon([(mid + 4, 32), (mid + 62, 48), (mid + 4, 66)], fill=c('e9973a'))
    size = max(4, int(size))
    return im.resize((size, size), Image.Resampling.LANCZOS)


def peaks(g, rng):
    """Three uneven rows of mountains along every closed range, open where a cleft goes through."""
    out = []
    for r in g.data.get('ranges', []):
        gaps = [((a['u'], a['v']), (b['u'], b['v']), c.get('floor', 7) + 11) for c in r['clefts'] for a, b in zip(c['points'], c['points'][1:])]
        def clear(u, v, wide):
            for (au, av), (bu, bv), room in gaps:
                du, dv = bu - au, bv - av
                t = min(1, max(0, ((u - au) * du + (v - av) * dv) / (du * du + dv * dv)))
                if math.hypot(u - au - t * du, v - av - t * dv) < wide * 0.44 + room:
                    return False
            # Nor over the falls: the foot of the drawing keeps off the water.
            return all(g.read(g.riacho, u + x * wide, v - y * wide) > 5 for x in (-0.45, -0.22, 0, 0.22, 0.45) for y in (0, 0.42))
        spine = [(p['u'], p['v']) for p in r['points']]
        for row, (aside, big, gap) in enumerate(((32, 62, 50), (0, 88, 58), (-37, 66, 52))):
            for (au, av), (bu, bv) in zip(spine, spine[1:]):
                run = math.hypot(bu - au, bv - av)
                n = max(1, round(run / gap))
                for k in range(n):
                    t = (k + 0.5 + rng.uniform(-0.28, 0.28)) / n
                    u, v = au + (bu - au) * t, av + (bv - av) * t + aside + rng.uniform(-9, 9)
                    size = big * rng.uniform(0.76, 1.26)
                    if not clear(u, v, size):
                        size *= 0.55
                        if not clear(u, v, size):
                            continue
                    # Anchored at its foot: the middle of the drawing stands on the line of the peaks.
                    out.append((v - size * 0.42, u, 'montanha', size))
    return out


def plant(g, art_img, light):
    """The real woods, thinned to a readable rhythm and drawn larger than life, back to front."""
    px = g.px
    rng = np.random.default_rng(5)
    # Layer -> (room it takes on the map in metres, drawn size, stamp). The smallest plants are left to the ground colour.
    drawn = {
        'arvore_copa': (8.6, 15.5, 'copa'), 'cipreste': (8.2, 15.5, 'pinheiro'), 'laranjeira': (9.4, 12.2, 'laranja'), 'pereira': (9.4, 12.2, 'pera'),
        'rocha_grande': (10.5, 8.2, 'pedra'), 'penedo': (10.5, 9.4, 'pedra'), 'pedra': (10.5, 9.8, 'pedra'), 'figueira': (15, 23, 'copa_escura'), 'jequitiba': (11, 20, 'copa'), 'mangueira': (10.5, 17, 'copa_escura'),
        'araucaria': (9, 18, 'araucaria'), 'ipe_rosa': (8.6, 14.5, 'flor_rosa'), 'ipe_amarelo': (8.6, 13.5, 'flor_amarela'),
        'jacaranda': (9, 14.5, 'flor_lilas'), 'flamboyant': (10, 15, 'flor_vermelha'), 'quaresmeira': (8, 11, 'flor_roxa'),
        'paineira': (11, 18.5, 'flor_palida'), 'sapucaia': (9.5, 15.5, 'cobre'), 'manaca': (7.5, 9.5, 'flor_lilas'),
        'chorao': (9, 14, 'copa_clara'), 'cajueiro': (9, 12, 'copa'), 'jabuticabeira': (8, 10.5, 'copa_escura'), 'embauba': (8, 12.5, 'copa_clara'),
        'coqueiro': (7.5, 15.5, 'palmeira'), 'buriti': (7.5, 14.5, 'palmeira'), 'jucara': (8, 13, 'palmeira'),
    }
    rule = {layer: (gap, size) for layer, (gap, size, _) in drawn.items()}
    kind_of = {layer: kind for layer, (_, _, kind) in drawn.items()}
    taken, chosen = {}, []
    joined = bool(neighbour(g.data))
    ancient = [(p['u'], p['v']) for p in g.data['pois'] if p['kind'] == 'arvore_ancia']
    places = g.data.get('landmarks', [])
    keep = [(u, v, 28) for u, v in ancient] + [(p['u'], p['v'] + 3, 24 if p['kind'] == 'sete_sinos' else 14) for p in places]
    for p in sorted(g.plants, key=lambda p: -float(p['escala'])):
        if p['camada'] not in rule:
            continue
        gap, size = rule[p['camada']]
        u, v = float(p['u']), float(p['v'])
        # A crown over the shared line would be cut by the sheet of the neighbour.
        if joined and v > g.data['sizeV'] - size * 0.9:
            continue
        way = g.read(g.trilha, u, v)
        # The peaks of a range are drawn over its boulders.
        if kind_of[p['camada']] == 'pedra' and g.read(g.serra, u, v) > 0.4:
            continue
        if way < 5.2 or g.read(g.riacho, u, v) < 5 or g.read(g.lago, u, v) < 3 or any(math.hypot(u - a, v - b) < away for a, b, away in keep):
            continue
        cell = (int(u // 12), int(v // 12))
        near = [q for a in (-1, 0, 1) for b in (-1, 0, 1) for q in taken.get((cell[0] + a, cell[1] + b), ())]
        if any(math.hypot(u - q[0], v - q[1]) < (gap + q[2]) / 2 for q in near):
            continue
        taken.setdefault(cell, []).append((u, v, gap))
        chosen.append((v, u, kind_of[p['camada']], size * rng.uniform(0.88, 1.14)))
    chosen += [(v - 4, u, 'ancia', 66) for u, v in ancient] + [(p['v'] - 3, p['u'], p['kind'], {'taberna': 25, 'casarao': 25, 'paiol': 24, 'gruta': 27, 'sete_sinos': 44}.get(p['kind'], 24)) for p in places]
    chosen += peaks(g, rng)
    chosen.sort(reverse=True)

    shadows = Image.new('L', art_img.size)
    d = ImageDraw.Draw(shadows)
    for v, u, kind, size in chosen:
        x, y = g.at(u, v)
        r = size * px * (0.2 if kind in ('pinheiro', 'palmeira', 'araucaria') else 0.3)
        d.ellipse((x - r * 0.55, y - r * 0.42, x + r * 1.65, y + r * 0.5), fill=150)
    shadows = shadows.filter(ImageFilter.GaussianBlur(0.8 * px))
    art_img.paste((58, 74, 70), mask=shadows.point(lambda a: int(a * 0.72)))

    cache = {}
    for v, u, kind, size in chosen:
        step = round(size * 2) / 2
        key = (kind, step, int(rng.integers(5)))
        if key not in cache:
            cache[key] = stamp(kind, step * px, key[2] * 7 + 1)
        s = cache[key]
        x, y = g.at(u, v)
        art_img.paste(s, (int(x - s.width / 2), int(y - s.height * 0.92)), s)
    return len(chosen)


def bridges(g, art_img):
    k = 4
    px = g.px
    for b in g.data['bridges']:
        a, e = g.at(b['u0'], b['v0']), g.at(b['u1'], b['v1'])
        long = math.hypot(e[0] - a[0], e[1] - a[1]) + 6 * px
        wide = 7.4 * px
        w, h = int(long + 4 * px), int(wide + 4 * px)
        im = Image.new('RGBA', (w * k, h * k))
        d = ImageDraw.Draw(im)
        x0, y0, x1, y1 = 2 * px * k, 2 * px * k, (w - 2 * px) * k, (h - 2 * px) * k
        d.rectangle((x0, y0, x1, y1), fill=(66, 44, 30, 255))
        n = max(5, int(long / (2.1 * px)))
        for i in range(n):
            p, q = x0 + (x1 - x0) * i / n, x0 + (x1 - x0) * (i + 1) / n
            tone = [(196, 148, 92), (181, 131, 78), (207, 161, 104)][i % 3]
            d.rectangle((p + 0.22 * px * k, y0 + 0.7 * px * k, q - 0.22 * px * k, y1 - 0.7 * px * k), fill=tone + (255,))
        rail = 1.15 * px * k
        for y in (y0 - 0.2 * px * k, y1 + 0.2 * px * k - rail):
            d.rectangle((x0 - px * k * 0.6, y, x1 + px * k * 0.6, y + rail), fill=(74, 48, 32, 255))
            d.rectangle((x0 - px * k * 0.6, y + rail * 0.25, x1 + px * k * 0.6, y + rail * 0.6), fill=(226, 184, 124, 255))
        im = im.rotate(-math.degrees(math.atan2(e[1] - a[1], e[0] - a[0])), Image.Resampling.BICUBIC, expand=True)
        im = im.resize((im.width // k, im.height // k), Image.Resampling.LANCZOS)
        art_img.paste(im, (int((a[0] + e[0] - im.width) / 2), int((a[1] + e[1] - im.height) / 2)), im)


def flowers(g, art_img):
    rng = np.random.default_rng(17)
    d = ImageDraw.Draw(art_img)
    px = g.px
    tones = [(255, 252, 240), (252, 222, 98), (255, 252, 240), (244, 170, 150)]
    for _ in range(round(9000 * g.area)):
        u, v = rng.random() * g.data['sizeU'], rng.random() * g.data['sizeV']
        if g.read(g.flores, u, v) < 0.25 + rng.random() * 0.6 or g.read(g.trilha, u, v) < 4.5:
            continue
        x, y = g.at(u, v)
        r = rng.uniform(0.6, 1.05) * px
        d.ellipse((x - r * 0.8, y - r * 0.4, x + r * 1.3, y + r * 1.3), fill=(120, 140, 80))
        d.ellipse((x - r, y - r, x + r, y + r), fill=tones[int(rng.integers(4))])


def main():
    data = json.loads((RES / f'Regions/{REGION}.json').read_text(encoding='utf-8'))
    g = Ground(data)
    wash = noise(g, 9, 31)
    art, light, cliff, gx, gy, soft, grain = paint_ground(g)
    hatch(g, art, cliff, gx, gy)
    paint_water(g, art, wash)
    paint_paths(g, art)
    img = Image.fromarray(np.clip(art * 255, 0, 255).astype('uint8'))
    tufts(g, img, cliff)
    flowers(g, img)
    bridges(g, img)
    count = plant(g, img, light)

    # Laid paper: grain everywhere, a warm cast, and a torn watercolour edge inside the margin.
    art = np.asarray(img, 'f') / 255
    art *= (0.965 + 0.06 * grain[..., None])
    art = art * 0.93 + art * rgb('ffe9c2') * 0.07
    y, x = np.mgrid[0:g.h, 0:g.w].astype('f')
    qx = np.maximum(np.maximum(MARGIN - x / g.px, x / g.px - (MARGIN + data['sizeU'])), 0)
    qy = np.maximum(np.maximum(MARGIN - y / g.px, y / g.px - (MARGIN + data['sizeV'])), 0)
    out = np.hypot(qx, qy)
    tear = 23 + (noise(g, 14, 41, 5) - 0.5) * 34
    alpha = smooth(1.5, -1.5, out - np.clip(tear, 4, 42))
    rim = np.exp(-((out - np.clip(tear, 4, 42) + 1.5) / 2.6) ** 2)
    art *= 1 - (1 - rgb('a98f62')) * (rim * 0.55)[..., None]
    alpha = np.where(out <= 0, 1, alpha)
    rgba = np.dstack([np.clip(art, 0, 1), alpha])
    target = Path(os.environ.get('MAPA_SAIDA') or RES / f'Maps/{REGION}.png')
    target.parent.mkdir(parents=True, exist_ok=True)
    Image.fromarray((rgba * 255 + 0.5).astype('uint8'), 'RGBA').save(target)
    print(f'{target.name}: {g.w} x {g.h}, {count} desenhos, {g.px:.3f} px/m')


if __name__ == '__main__':
    main()
