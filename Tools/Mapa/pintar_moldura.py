"""Paint what surrounds the region maps on the map screen: paper, clouds, compass rose, icons and the dark rim.

Usage: python Tools/Mapa/pintar_moldura.py      (writes Resources/World/Maps/*.png; no region data needed)
"""
import math
from pathlib import Path

import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageFont

OUT = Path(__file__).resolve().parents[2] / 'Zeldexile/Assets/Zeldexile/Resources/World/Maps'
INK, BRASS, DARK, TEAL = (45, 38, 34, 255), (229, 190, 116, 255), (12, 33, 42, 255), (24, 78, 86, 255)
CREAM, GOLD = (255, 246, 222, 255), (246, 178, 62, 255)


def tiling(n, cells, seed, octaves):
    """Noise that repeats without a seam, 0..1."""
    rng = np.random.default_rng(seed)
    total = np.zeros((n, n), 'f')
    for o in range(octaves):
        c = cells * 2 ** o
        grid = np.pad(rng.random((c, c)).astype('f'), 3, 'wrap')
        big = Image.fromarray(grid, 'F').resize(((c + 6) * n // c,) * 2, Image.Resampling.BICUBIC)
        cut = 3 * n // c
        total += np.asarray(big, 'f')[cut:cut + n, cut:cut + n] * 0.55 ** o
    lo, hi = np.percentile(total, (0.5, 99.5))
    return np.clip((total - lo) / (hi - lo), 0, 1)


def paper():
    n = 1024
    base, stain, fibre = tiling(n, 4, 1, 4), tiling(n, 2, 2, 5), tiling(n, 256, 3, 2)
    c = np.empty((n, n, 3), 'f')
    c[:] = (228, 209, 166)
    c += (base[..., None] - 0.5) * 17 + (fibre[..., None] - 0.5) * 12
    c -= np.array([14, 22, 34], 'f') * (np.clip(stain - 0.62, 0, 1) * 1.6)[..., None]
    ring = np.exp(-((stain - 0.66) / 0.012) ** 2)
    c -= np.array([22, 28, 34], 'f') * ring[..., None] * 0.35
    Image.fromarray(np.clip(c, 0, 255).astype('uint8')).save(OUT / 'papel.png')


def clouds():
    """Three drifts of mist in pen and wash, 512 x 256 each, stacked."""
    k, sheet = 3, Image.new('RGBA', (512, 768))
    puffs = [[(110, 168, 46), (172, 128, 62), (256, 104, 78), (342, 130, 60), (404, 168, 44)],
             [(96, 172, 38), (150, 144, 52), (224, 128, 62), (300, 102, 70), (372, 144, 54), (428, 176, 34)],
             [(140, 166, 46), (214, 122, 66), (296, 136, 62), (368, 168, 42)]]
    for row, lobes in enumerate(puffs):
        mask = Image.new('L', (512 * k, 256 * k))
        d = ImageDraw.Draw(mask)
        for x, y, r in lobes:
            d.ellipse([c * k for c in (x - r, y - r, x + r, y + r)], fill=255)
        x0, x1 = lobes[0][0] - lobes[0][2] * 1.2, lobes[-1][0] + lobes[-1][2] * 1.2
        d.rounded_rectangle([c * k for c in (x0, 160, x1, 212)], 26 * k, fill=255)
        d.rectangle([0, 212 * k, 512 * k, 256 * k], fill=0)
        inner = mask.filter(ImageFilter.MinFilter(11))
        im = Image.new('RGBA', mask.size)
        im.paste((122, 96, 66, 255), mask=mask)
        shade = np.zeros((256 * k, 512 * k, 4), 'uint8')
        t = np.linspace(0, 1, 256 * k)[:, None]
        for c, (a, b) in enumerate(((255, 226), (250, 209), (235, 172))):
            shade[..., c] = (a + (b - a) * np.clip(t * 1.5 - 0.35, 0, 1)).astype('uint8')
        shade[..., 3] = 255
        im.paste(Image.fromarray(shade, 'RGBA'), mask=inner)
        d = ImageDraw.Draw(im)
        for x, y, r in lobes:
            for q, (a, b) in ((0.66, (196, 318)), (0.4, (170, 300))):
                d.arc([c * k for c in (x - r * q, y - r * q, x + r * q, y + r * q)], a, b, fill=(150, 122, 86, 255), width=round(2.2 * k))
        alpha = np.asarray(im.getchannel('A'), 'f') * np.clip((1 - t) * 3.6 - 0.72, 0, 1)
        im.putalpha(Image.fromarray(alpha.astype('uint8')))
        sheet.paste(im.resize((512, 256), Image.Resampling.LANCZOS), (0, 256 * row))
    sheet.save(OUT / 'nuvens.png')


def rose():
    n, k = 512, 2
    im = Image.new('RGBA', (n * k, n * k))
    d = ImageDraw.Draw(im)
    c = n * k / 2

    def at(deg, r):
        a = math.radians(deg)
        return c + math.sin(a) * r * k, c - math.cos(a) * r * k

    def ring(r, w, colour):
        d.ellipse((c - r * k, c - r * k, c + r * k, c + r * k), outline=colour, width=round(w * k))

    ring(166, 13, INK)
    ring(163, 7, BRASS)
    ring(142, 2.5, INK)
    for i in range(72):
        d.line([at(i * 5, 142), at(i * 5, 152 if i % 2 else 147)], fill=INK, width=2 * k)
    for start, reach, half, tones in ((45, 128, 25, ((176, 138, 82, 255), (236, 208, 150, 255))),
                                      (0, 194, 31, ((20, 78, 88, 255), (70, 168, 170, 255)))):
        for i in range(4):
            a = start + i * 90
            tip, left, right = at(a, reach), at(a - 45, half * 1.41), at(a + 45, half * 1.41)
            d.polygon([tip, left, (c, c), right], fill=INK)
            shrink = lambda p, s=0.95: (c + (p[0] - c) * s, c + (p[1] - c) * s)
            tip, left, right = shrink(at(a, reach - 7)), shrink(left, 0.86), shrink(right, 0.86)
            if a == 0:
                tones = ((196, 96, 42, 255), (246, 170, 74, 255))
            elif start == 0:
                tones = ((20, 78, 88, 255), (70, 168, 170, 255))
            d.polygon([tip, right, (c, c)], fill=tones[0])
            d.polygon([tip, left, (c, c)], fill=tones[1])
    for r, colour in ((17, INK), (13, BRASS), (7, TEAL)):
        d.ellipse((c - r * k, c - r * k, c + r * k, c + r * k), fill=colour)
    font = ImageFont.truetype('georgiab.ttf', 44 * k)
    for text, a in (('N', 0), ('L', 90), ('S', 180), ('O', 270)):
        d.text(at(a, 222), text, font=font, fill=INK, anchor='mm', stroke_width=5 * k, stroke_fill=(246, 232, 198, 255))
        d.text(at(a, 222), text, font=font, fill=(176, 78, 34, 255) if a == 0 else INK, anchor='mm')
    im.resize((n, n), Image.Resampling.LANCZOS).save(OUT / 'rosa.png')


def icons():
    """4 x 2 cells of 128 px, in the order of WorldMap.Icon."""
    k = 6
    cells = []

    def seal(draw):
        im = Image.new('RGBA', (128 * k, 128 * k))
        shade = Image.new('RGBA', im.size)
        ImageDraw.Draw(shade).ellipse([v * k for v in (13, 19, 115, 121)], fill=(24, 18, 12, 150))
        im.alpha_composite(shade.filter(ImageFilter.GaussianBlur(4 * k)))
        d = ImageDraw.Draw(im)
        for r, colour in ((52, DARK), (49, BRASS), (43, DARK), (41, TEAL)):
            d.ellipse([v * k for v in (64 - r, 64 - r, 64 + r, 64 + r)], fill=colour)
        d.ellipse([v * k for v in (64 - 36, 64 - 36, 64 + 36, 64 + 36)], outline=(66, 138, 140, 255), width=round(1.4 * k))
        p = lambda pts, fill=CREAM: d.polygon([(x * k, y * k) for x, y in pts], fill=fill)
        l = lambda pts, w, fill=CREAM: d.line([(x * k, y * k) for x, y in pts], fill=fill, width=round(w * k), joint='curve')
        o = lambda x, y, r, fill=CREAM: d.ellipse([v * k for v in (x - r, y - r, x + r, y + r)], fill=fill)
        draw(d, p, l, o)
        cells.append(im)

    def lookout(d, p, l, o):
        p([(34, 86), (57, 48), (70, 69), (78, 58), (96, 86)])
        p([(57, 48), (49.5, 60.5), (56, 65), (60, 60), (65, 61)], GOLD)
        l([(57, 48), (57, 31)], 3)
        p([(57, 30), (74, 35.5), (57, 41)], GOLD)

    def tree(d, p, l, o):
        p([(59, 62), (69, 62), (72, 92), (56, 92)])
        for x, y, r in ((49, 56, 15), (79, 56, 15), (64, 45, 18), (64, 60, 14)):
            o(x, y, r)
        for x, y in ((50, 54), (64, 42), (78, 57), (64, 60)):
            o(x, y, 4.2, GOLD)

    def falls(d, p, l, o):
        p([(34, 40), (50, 40), (50, 47), (34, 47)])
        p([(78, 40), (94, 40), (94, 47), (78, 47)])
        for x, y in ((53, 78), (60, 84), (68, 84), (75, 78)):
            l([(x, 40), (x, y)], 4.6, (168, 232, 232, 255))
        for y in (88, 96):
            l([(38 + t * 2, y + math.sin(t * 0.72) * 2.4 - 2) for t in range(27)], 3.6)

    def bridge(d, p, l, o):
        arc = [(34 + t, 70 - math.sin(t / 60 * math.pi) * 17) for t in range(0, 61, 3)]
        l(arc, 6.5)
        l([(x, y - 15) for x, y in arc], 3, GOLD)
        for i in (0, 5, 10, 15, 20):
            l([arc[i], (arc[i][0], arc[i][1] - 18)], 3.6)
        l([(38 + t * 2, 89 + math.sin(t * 0.72) * 2.4) for t in range(27)], 3.6, (168, 232, 232, 255))

    def ruins(d, p, l, o):
        d.arc([v * k for v in (39, 33, 89, 83)], 118, 62, fill=CREAM, width=8 * k)
        o(64, 58, 9, GOLD)
        o(64, 58, 4.6, TEAL)
        p([(37, 83), (91, 83), (95, 93), (33, 93)])

    def camp(d, p, l, o):
        p([(64, 36), (97, 90), (31, 90)])
        p([(64, 54), (78, 90), (50, 90)], TEAL)
        p([(64, 66), (71, 81), (64, 88), (57, 81)], GOLD)
        l([(64, 40), (60, 30)], 3)
        l([(64, 40), (68, 30)], 3)

    def tavern(d, p, l, o):
        p([(43, 46), (77, 46), (75, 92), (45, 92)])
        d.arc([v * k for v in (68, 54, 96, 84)], -82, 82, fill=CREAM, width=6 * k)
        for x in (52, 60, 68):
            l([(x, 56), (x, 86)], 3, TEAL)
        for x, y, r in ((46, 44, 8), (57, 39, 10), (69, 42, 9)):
            o(x, y, r, GOLD)

    def house(d, p, l, o):
        p([(64, 32), (99, 62), (92, 68), (64, 44), (36, 68), (29, 62)], GOLD)
        p([(64, 48), (88, 69), (88, 93), (40, 93), (40, 69)])
        p([(57, 74), (71, 74), (71, 93), (57, 93)], TEAL)
        p([(82, 36), (89, 36), (89, 52), (82, 46)])

    def cave(d, p, l, o):
        p([(30, 93), (36, 62), (50, 40), (70, 34), (88, 48), (98, 93)])
        p([(47, 93), (50, 72), (64, 58), (79, 72), (82, 93)], TEAL)
        for x, y in ((56, 74), (64, 80), (72, 73)):
            p([(x - 3.5, y - 12), (x + 3.5, y - 12), (x, y)])
        o(64, 91, 4, GOLD)

    for draw in (lookout, tree, falls, bridge, ruins, camp):
        seal(draw)

    # The traveller: a bright arrow that points north before it is turned.
    im = Image.new('RGBA', (128 * k, 128 * k))
    shape = [(64, 22), (97, 101), (64, 84), (31, 101)]
    grow = lambda s: [((64 + (x - 64) * s) * k, (70 + (y - 70) * s) * k) for x, y in shape]
    shade = Image.new('RGBA', im.size)
    ImageDraw.Draw(shade).polygon(grow(1.12), fill=(20, 14, 10, 190))
    im.alpha_composite(shade.filter(ImageFilter.GaussianBlur(5 * k)))
    d = ImageDraw.Draw(im)
    d.polygon(grow(1.16), fill=DARK)
    d.polygon(grow(1.02), fill=CREAM)
    inner = grow(0.8)
    d.polygon([inner[0], inner[1], inner[2]], fill=(214, 84, 34, 255))
    d.polygon([inner[0], inner[2], inner[3]], fill=(255, 152, 62, 255))
    cells.append(im)

    # What the camera sees: a fan of light that fades with distance.
    y, x = np.mgrid[0:128, 0:128].astype('f') + 0.5
    far, off = np.hypot(x - 64, y - 64) / 63, np.degrees(np.abs(np.arctan2(x - 64, 64 - y)))
    fan = np.clip((34 - off) / 4, 0, 1) * np.clip(1 - far, 0, 1) ** 0.8
    cone = np.dstack([np.full_like(x, v) for v in (255, 250, 226)] + [fan * 235]).astype('uint8')
    cells.append(Image.fromarray(cone, 'RGBA').resize((128 * k, 128 * k)))

    for draw in (tavern, house, cave):
        seal(draw)
    sheet = Image.new('RGBA', (512, 512))
    for i, cell in enumerate(cells):
        sheet.paste(cell.resize((128, 128), Image.Resampling.LANCZOS), (i % 4 * 128, i // 4 * 128))
    sheet.save(OUT / 'icones.png')


def rim():
    y, x = (np.mgrid[0:256, 0:256].astype('f') + 0.5) / 128 - 1
    edge = np.clip((np.abs(x) ** 5 + np.abs(y) ** 5) ** 0.2, 0, 1.2)
    rough = tiling(256, 8, 9, 4)
    a = np.clip((edge - 0.72 + (rough - 0.5) * 0.09) / 0.3, 0, 1) ** 1.8 * 190
    Image.fromarray(np.dstack([np.full_like(a, v) for v in (58, 34, 16)] + [a]).astype('uint8'), 'RGBA').save(OUT / 'borda.png')


OUT.mkdir(parents=True, exist_ok=True)
for paint in (paper, clouds, rose, icons, rim):
    paint()
